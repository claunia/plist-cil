// plist-cil - An open source library to parse and generate property lists for .NET
// Copyright (C) 2015-2025 Natalia Portillo
//
// This code is based on:
// plist - An open source library to parse and generate property lists
// Copyright (C) 2014 Daniel Dreibrodt
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Claunia.PropertyList;

/// <summary>
///     <para>
///         Parses property lists that are in Apple's binary format. Use this class when you are sure about the format of
///         the property list. Otherwise use the PropertyListParser class.
///     </para>
///     <para>
///         Parsing is done by calling the static <see cref="Parse(byte[])" />, <see cref="Parse(FileInfo)" /> and
///         <see cref="Parse(Stream)" /> methods.
///     </para>
/// </summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public class BinaryPropertyListParser
{
    static readonly Encoding utf16BigEndian = Encoding.GetEncoding("UTF-16BE");

    /// <summary>
    ///     The number of objects that repeated references to arrays, dictionaries and sets may add to the parsed object
    ///     tree. An array, dictionary or set that is referenced more than once is parsed only once, but it occurs in the
    ///     object tree once per reference, together with everything it contains. Nesting such references lets a small
    ///     file describe an exponentially large tree (GHSA-2w5w-r4rc-9c47). Only writers that merge equal containers
    ///     produce such references; Core Foundation does not.
    /// </summary>
    const int MAX_SHARED_CONTAINER_OBJECTS = 1_000_000;

    /// <summary>Major version of the property list format</summary>
    int majorVersion;

    /// <summary>Minor version of the property list format</summary>
    int minorVersion;

    /// <summary>Number of objects in the property list</summary>
    int numObjects;

    /// <summary>Length of an object reference in bytes</summary>
    int objectRefSize;

    /// <summary>Offset of the offset table, which is also the end of the object data</summary>
    int offsetTableOffset;

    /// <summary>
    ///     For each object ID the lowest object ID that has the same offset in the offset table, or <c>null</c> if no
    ///     two object IDs have the same offset. Parsed objects are kept under this ID.
    /// </summary>
    int[] sharedObjectIds;

    /// <summary>The parsed objects by their shared object ID.</summary>
    NSObject[] parsedObjects;

    /// <summary>
    ///     The number of objects that each parsed object stands for in the object tree, by shared object ID: itself and,
    ///     for an array, dictionary or set, everything it contains. Zero for an object that has not been parsed yet.
    /// </summary>
    long[] expandedSizes;

    /// <summary>The number of objects in the object tree parsed so far, counting every occurrence.</summary>
    long expandedObjectCount;

    /// <summary>How many of those objects were added by repeated references to containers.</summary>
    long sharedContainerObjectCount;

    /// <summary>The number of sets that are currently being parsed, as sets can be nested.</summary>
    int setDepth;

    /// <summary>The number of bytes of the object data that the objects parsed so far have claimed.</summary>
    long claimedObjectBytes;

    /// <summary>
    ///     The offsets of the objects that are currently being parsed, to detect cyclic references. Property lists
    ///     are usually nested only a few levels deep, so searching this stack is faster than hashing.
    /// </summary>
    readonly int[] offsetsBeingParsed = new int[PropertyListParser.MAX_NESTING_DEPTH];

    /// <summary>The number of objects that are currently being parsed.</summary>
    int parseDepth;

    /// <summary>The table holding the information at which offset each object is found</summary>
    int[] offsetTable;

    /// <summary>Protected constructor so that instantiation is fully controlled by the static parse methods.</summary>
    /// <see cref="Parse(byte[])" />
    protected BinaryPropertyListParser() {}

    /// <summary>Parses a binary property list from a byte array.</summary>
    /// <param name="data">The binary property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    public static NSObject Parse(byte[] data) => Parse(data.AsSpan());

    /// <summary>Parses a binary property list from a byte array.</summary>
    /// <param name="data">The binary property list's data.</param>
    /// <param name="offset">The length of the property list.</param>
    /// <param name="count">The offset at which to start reading the property list.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    public static NSObject Parse(byte[] data, int offset, int length) => Parse(data.AsSpan(offset, length));

    /// <summary>Parses a binary property list from a byte span.</summary>
    /// <param name="data">The binary property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    public static NSObject Parse(ReadOnlySpan<byte> data)
    {
        var parser = new BinaryPropertyListParser();

        return parser.DoParse(data);
    }

    /// <summary>Parses a binary property list from a byte array.</summary>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <param name="bytes">The binary property list's data.</param>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    protected NSObject DoParse(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length < 8)
            throw new PropertyListFormatException("The available binary property list data is too short.");

        if(bytes[0] != 'b'                 ||
           bytes[1] != 'p'                 ||
           bytes[2] != 'l'                 ||
           bytes[3] != 'i'                 ||
           bytes[4] != 's'                 ||
           bytes[5] != 't'                 ||
           bytes[6] is < (byte)'0' or > (byte)'9' ||
           bytes[7] is < (byte)'0' or > (byte)'9')
        {
            string magic = Encoding.ASCII.GetString(bytes.Slice(0, 8).ToArray());

            throw new PropertyListFormatException("The binary property list has an invalid file header: " + magic);
        }

        majorVersion = bytes[6] - 0x30; //ASCII number
        minorVersion = bytes[7] - 0x30; //ASCII number

        // 0.0 - OS X Tiger and earlier
        // 0.1 - Leopard
        // 0.? - Snow Leopard
        // 1.5 - Lion
        // 2.0 - Snow Lion

        if(majorVersion > 0)
        {
            throw new PropertyListFormatException("Unsupported binary property list format: v" +
                                                  majorVersion                                 +
                                                  "."                                          +
                                                  minorVersion                                 +
                                                  ". "                                         +
                                                  "Version 1.0 and later are not yet supported.");
        }

        if(bytes.Length < 40 /* header + trailer length */)
        {
            throw new
                PropertyListFormatException("The binary property list does not contain a complete object offset table.");
        }

        /*
         * Handle trailer, last 32 bytes of the file
         */
        ReadOnlySpan<byte> trailer = bytes.Slice(bytes.Length - 32, 32);

        //6 null bytes (index 0 to 5)
        int offsetSize = trailer[6];
        objectRefSize = trailer[7];
        ulong numObjectsValue        = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(8,  8));
        ulong topObjectValue         = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(16, 8));
        ulong offsetTableOffsetValue = BinaryPrimitives.ReadUInt64BigEndian(trailer.Slice(24, 8));

        // Validate the consistency of the trailer against the actual data size. Like Core Foundation, offsets and
        // object references must be between 1 and 8 bytes long, and the top object must be one of the objects.
        ulong dataLength = (ulong)bytes.Length;

        if(offsetSize is < 1 or > 8                                          ||
           objectRefSize is < 1 or > 8                                       ||
           numObjectsValue        > int.MaxValue                             ||
           topObjectValue         >= numObjectsValue                         ||
           offsetTableOffsetValue > dataLength                               ||
           (numObjectsValue + 1) * (ulong)offsetSize > dataLength - offsetTableOffsetValue)
        {
            throw new
                PropertyListFormatException("The binary property list contains a corrupted object offset table.");
        }

        numObjects        = (int)numObjectsValue;
        offsetTableOffset = (int)offsetTableOffsetValue;
        int topObject = (int)topObjectValue;

        /*
         * Handle offset table. Its size is limited by the length of the data, as validated above. Offsets that lie
         * beyond the offset table are only rejected when the object is referenced.
         */
        offsetTable = new int[numObjects];

        for(int i = 0; i < numObjects; i++)
        {
            ulong objectOffset = ReadUnsignedBigEndian(bytes.Slice(offsetTableOffset + i * offsetSize, offsetSize));

            offsetTable[i] = objectOffset > (ulong)offsetTableOffset ? -1 : (int)objectOffset;
        }

        sharedObjectIds = FindSharedObjectIds();
        parsedObjects   = new NSObject[numObjects];
        expandedSizes   = new long[numObjects];

        return ParseObject(bytes, topObject);
    }

    /// <summary>
    ///     Finds, for each object ID, the lowest object ID that has the same offset. Object IDs that have the same
    ///     offset share one object, like in Core Foundation.
    /// </summary>
    /// <returns>The shared object IDs, or <c>null</c> if no two object IDs have the same offset.</returns>
    int[] FindSharedObjectIds()
    {
        // Writers store the objects in the order of their IDs, so the offsets normally increase
        int previousOffset = -1;
        int increasing     = 0;

        for(; increasing < numObjects; increasing++)
        {
            if(offsetTable[increasing] <= previousOffset) break;

            previousOffset = offsetTable[increasing];
        }

        if(increasing == numObjects) return null;

        var lowestIdsByOffset = new Dictionary<int, int>();
        int[] sharedIds       = new int[numObjects];

        for(int id = 0; id < numObjects; id++)
        {
            int offset = offsetTable[id];

            // Invalid offsets are rejected before the shared ID is used
            if(offset < 0)
            {
                sharedIds[id] = id;

                continue;
            }

            if(!lowestIdsByOffset.TryGetValue(offset, out int lowestId))
            {
                lowestId                  = id;
                lowestIdsByOffset[offset] = id;
            }

            sharedIds[id] = lowestId;
        }

        return sharedIds;
    }

    /// <summary>Reads an unsigned big-endian integer of up to 8 bytes.</summary>
    static ulong ReadUnsignedBigEndian(ReadOnlySpan<byte> bytes)
    {
        ulong value = 0;

        foreach(byte b in bytes) value = value << 8 | b;

        return value;
    }

    /// <summary>Parses a binary property list from an input stream.</summary>
    /// <param name="fs">The input stream that points to the property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    public static NSObject Parse(Stream fs)
    {
        //Read all bytes into a list
        byte[] buf = PropertyListParser.ReadAll(fs);

        // Don't close the stream - that would be the responsibility of code that class
        // Parse
        return Parse(buf);
    }

    /// <summary>Parses a binary property list file.</summary>
    /// <param name="f">The binary property list file</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    public static NSObject Parse(FileInfo f)
    {
        using FileStream fs = f.OpenRead();

        return Parse(fs);
    }

    /// <summary>Gets the offset of an object in the property list data, validating the object ID and its offset.</summary>
    /// <param name="obj">The object ID.</param>
    /// <returns>The offset of the object.</returns>
    /// <exception cref="PropertyListFormatException">When the object ID or its offset are invalid.</exception>
    protected int GetOffset(int obj)
    {
        // An object ID of 2^31 or more is negative as an int
        if(obj < 0 || obj >= numObjects)
        {
            throw new PropertyListFormatException("The given binary property list contains an invalid object identifier (" +
                                                  (uint)obj                                                              +
                                                  ").");
        }

        int offset = offsetTable[obj];

        if(offset < 0)
        {
            throw new PropertyListFormatException("The given binary property list contains an invalid object offset for object " +
                                                  obj                                                                           +
                                                  ".");
        }

        return offset;
    }

    /// <summary>
    ///     Parses an object inside the currently parsed binary property list. For the format specification check
    ///     <a href="http://www.opensource.apple.com/source/CF/CF-855.17/CFBinaryPList.c">
    ///         Apple's binary property list parser
    ///         implementation
    ///     </a>
    ///     .
    /// </summary>
    /// <returns>The parsed object.</returns>
    /// <param name="obj">The object ID.</param>
    /// <exception cref="PropertyListFormatException">When the property list's format could not be parsed.</exception>
    protected virtual NSObject ParseObject(ReadOnlySpan<byte> bytes, int obj)
    {
        int offset = GetOffset(obj);

        // An object is identified by its offset, as object IDs that have the same offset share it
        if(parseDepth >= PropertyListParser.MAX_NESTING_DEPTH)
            throw new PropertyListFormatException(PropertyListParser.NESTING_DEPTH_EXCEEDED_MESSAGE);

        for(int i = 0; i < parseDepth; i++)
        {
            if(offsetsBeingParsed[i] == offset)
                throw new PropertyListFormatException("The given binary property list contains a cyclic reference.");
        }

        offsetsBeingParsed[parseDepth++] = offset;

        try
        {
            return ParseSharedObject(bytes, obj, offset);
        }
        finally
        {
            parseDepth--;
        }
    }

    NSObject ParseSharedObject(ReadOnlySpan<byte> bytes, int obj, int offset)
    {
        // An object that is referenced more than once is parsed only once
        int sharedId = sharedObjectIds?[obj] ?? obj;

        long parsedSize = expandedSizes[sharedId];

        if(parsedSize != 0)
        {
            CountRepeatedReference(parsedSize);

            NSObject parsed = parsedObjects[sharedId];

            // Containers are shared, like in Core Foundation. Every other reference gets its own instance, which
            // shares the immutable contents, so that BinaryPropertyListWriter writes them again like Apple does.
            return parsed is null or NSArray or NSDictionary or NSSet ? parsed : parsed.ShallowCopy();
        }

        // The objects that this object contains are counted while it is parsed
        long countBefore = expandedObjectCount;

        var      location = new BinaryLocationInformation(obj, offset);
        NSObject result;

        // A filter that never catches sets the location without nesting the exception handling, which rethrowing
        // from each of the nested objects would do
        try
        {
            result = ParseObject(bytes, obj, offset);
        }
        catch(PropertyListFormatException ex) when (ex.SetLocationIfUnknown(location))
        {
            throw; // Never reached, the filter does not catch
        }

        if(result != null) result.LocationInformation = location;

        expandedSizes[sharedId] = ++expandedObjectCount - countBefore;
        parsedObjects[sharedId] = result;

        return result;
    }

    void CountRepeatedReference(long expandedSize)
    {
        expandedObjectCount += expandedSize;

        // Not a container, or an empty one: the tree only grows by the reference itself
        if(expandedSize == 1) return;

        // A set compares its elements when they are added, which walks all they contain
        if(setDepth > 0)
        {
            throw new PropertyListFormatException("The binary property list contains a set with an array, dictionary or set in it that is referenced more than once.");
        }

        sharedContainerObjectCount += expandedSize;

        if(sharedContainerObjectCount > MAX_SHARED_CONTAINER_OBJECTS)
        {
            throw new PropertyListFormatException("The binary property list contains repeated references to arrays, dictionaries or sets that expand to more than " +
                                                  MAX_SHARED_CONTAINER_OBJECTS                                                                       +
                                                  " objects.");
        }
    }

    NSObject ParseObject(ReadOnlySpan<byte> bytes, int obj, int offset)
    {
        byte type    = bytes[offset];
        int  objType = (type & 0xF0) >> 4; //First  4 bits
        int  objInfo = type & 0x0F;        //Second 4 bits

        switch(objType)
        {
            case 0x0:
            {
                //Simple
                switch(objInfo)
                {
                    case 0x0:
                    {
                        //null object (v1.0 and later)
                        return null;
                    }
                    case 0x8:
                    {
                        //false
                        return new NSNumber(ValuePreprocessor.Preprocess(false, ValuePreprocessor.Type.BOOL));
                    }
                    case 0x9:
                    {
                        //true
                        return new NSNumber(ValuePreprocessor.Preprocess(true, ValuePreprocessor.Type.BOOL));
                    }
                    case 0xE: //16-byte UUID (v1.0 and later)
                    {
                        ClaimObjectBytes(offset, 17, "UID");

                        return new UID(bytes.Slice(offset + 1, 16));
                    }
                    case 0xC: //URL with no base URL (v1.0 and later)
                    case 0xD: //URL with base URL (v1.0 and later)
                    {
                        //TODO Implement binary URL parsing (not implemented in Core Foundation)
                        throw new PropertyListFormatException("The NSObject at offset " +
                                                              offset                    +
                                                              " is a URL, which is not supported.");
                    }
                    default:
                    {
                        throw new PropertyListFormatException(BuildTypeError(bytes, offset, "NSObject"));
                    }
                }
            }
            case 0x1:
            {
                //integer
                int length = 1 << objInfo;
                ClaimObjectBytes(offset, length + 1L, "NSNumber");

                try
                {
                    return new NSNumber(ValuePreprocessor.Preprocess(bytes.Slice(offset + 1, length).ToArray(),
                                                                     ValuePreprocessor.Type.INTEGER),
                                        NSNumber.INTEGER);
                }
                catch(ArgumentException ex)
                {
                    throw new PropertyListFormatException(BuildTypeError(bytes, offset, "NSNumber"), ex);
                }
            }
            case 0x2:
            {
                //real
                int length = 1 << objInfo;
                ClaimObjectBytes(offset, length + 1L, "NSNumber");

                try
                {
                    return new NSNumber(ValuePreprocessor.Preprocess(bytes.Slice(offset + 1, length).ToArray(),
                                                                     ValuePreprocessor.Type.FLOATING_POINT),
                                        NSNumber.REAL);
                }
                catch(ArgumentException ex)
                {
                    throw new PropertyListFormatException(BuildTypeError(bytes, offset, "NSNumber"), ex);
                }
            }
            case 0x3:
            {
                //Date
                if(objInfo != 0x3)
                {
                    throw new
                        PropertyListFormatException("The given binary property list contains a date object of an unknown type (" +
                                                    objInfo +
                                                    ")");
                }

                ClaimObjectBytes(offset, 9, "NSDate");

                return new NSDate(ValuePreprocessor.Preprocess(bytes.Slice(offset + 1, 8).ToArray(),
                                                               ValuePreprocessor.Type.DATE));
            }
            case 0x4:
            {
                //Data
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int dataoffset);
                ClaimObjectBytes(offset + dataoffset, length, "NSData");

                return new NSData(ValuePreprocessor.Preprocess(CopyOfRange(bytes,
                                                                           offset + dataoffset,
                                                                           offset + dataoffset + length),
                                                               ValuePreprocessor.Type.DATA));
            }
            case 0x5:
            {
                //ASCII String, each character is 1 byte
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int stroffset);
                ClaimObjectBytes(offset + stroffset, length, "NSString content");

                return new NSString(ValuePreprocessor.Preprocess(bytes.Slice(offset + stroffset, length).ToArray(),
                                                                 ValuePreprocessor.Type.STRING),
                                    Encoding.ASCII);
            }
            case 0x6:
            {
                //UTF-16-BE String
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int stroffset);

                //UTF-16 characters can have variable length, but the Core Foundation reference implementation
                //assumes 2 byte characters, thus only covering the Basic Multilingual Plane
                ClaimObjectBytes(offset + stroffset, 2L * length, "NSString content");
                length *= 2;

                return new NSString(bytes.Slice(offset + stroffset, length), utf16BigEndian);
            }
            case 0x7:
            {
                //UTF-8 string (v1.0 and later)
                ReadLengthAndOffset(bytes, objInfo, offset, out int characters, out int strOffset);

                //UTF-8 characters can have variable length, so we need to calculate the byte length dynamically
                //by reading the UTF-8 characters one by one
                int length = CalculateUtf8StringLength(bytes, offset + strOffset, characters);
                ClaimObjectBytes(offset + strOffset, length, "NSString content");

                return new NSString(bytes.Slice(offset + strOffset, length), Encoding.UTF8);
            }
            case 0x8:
            {
                //UID (v1.0 and later)
                int length = objInfo + 1;
                ClaimObjectBytes(offset, length + 1L, "UID");

                try
                {
                    return new UID(bytes.Slice(offset + 1, length));
                }
                catch(ArgumentException ex)
                {
                    throw new PropertyListFormatException(BuildTypeError(bytes, offset, "UID"), ex);
                }
            }
            case 0xA:
            {
                //Array
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int arrayOffset);
                ClaimObjectBytes(offset + arrayOffset, (long)length * objectRefSize, "object reference list of the NSArray");

                var array = new NSArray(length);

                for(int i = 0; i < length; i++)
                {
                    int objRef =
                        (int)ParseUnsignedInt(bytes.Slice(offset + arrayOffset + i * objectRefSize, objectRefSize));

                    array.Add(ParseObject(bytes, objRef));
                }

                return array;
            }
            case 0xB:
            {
                //Ordered set (v1.0 and later)
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int contentOffset);
                ClaimObjectBytes(offset + contentOffset, (long)length * objectRefSize, "object reference list of the NSSet");

                var set                = new NSSet(true);
                var addedObjectOffsets = new HashSet<int>();

                setDepth++;

                for(int i = 0; i < length; i++)
                {
                    int objRef =
                        (int)ParseUnsignedInt(bytes.Slice(offset + contentOffset + i * objectRefSize, objectRefSize));

                    // A set contains each object only once
                    if(addedObjectOffsets.Add(GetOffset(objRef))) set.AddObject(ParseObject(bytes, objRef));
                }

                setDepth--;

                return set;
            }
            case 0xC:
            {
                //Set (v1.0 and later)
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int contentOffset);
                ClaimObjectBytes(offset + contentOffset, (long)length * objectRefSize, "object reference list of the NSSet");

                var set                = new NSSet();
                var addedObjectOffsets = new HashSet<int>();

                setDepth++;

                for(int i = 0; i < length; i++)
                {
                    int objRef =
                        (int)ParseUnsignedInt(bytes.Slice(offset + contentOffset + i * objectRefSize, objectRefSize));

                    // A set contains each object only once
                    if(addedObjectOffsets.Add(GetOffset(objRef))) set.AddObject(ParseObject(bytes, objRef));
                }

                setDepth--;

                return set;
            }
            case 0xD:
            {
                //Dictionary
                ReadLengthAndOffset(bytes, objInfo, offset, out int length, out int contentOffset);
                ClaimObjectBytes(offset + contentOffset, 2L * length * objectRefSize,
                                  "object reference lists of the NSDictionary");

                var dict = new NSDictionary(length);

                for(int i = 0; i < length; i++)
                {
                    int keyRef =
                        (int)ParseUnsignedInt(bytes.Slice(offset + contentOffset + i * objectRefSize, objectRefSize));

                    int valRef =
                        (int)ParseUnsignedInt(bytes.Slice(offset                 +
                                                          contentOffset          +
                                                          length * objectRefSize +
                                                          i      * objectRefSize,
                                                          objectRefSize));

                    NSObject key = ParseObject(bytes, keyRef);

                    if(key == null)
                    {
                        throw new PropertyListFormatException("The key #"                      +
                                                              (i + 1)                          +
                                                              " of the NSDictionary at offset " +
                                                              offset                           +
                                                              " is NULL.");
                    }

                    NSObject val = ParseObject(bytes, valRef);
                    dict.Add(key.ToString(), val);
                }

                return dict;
            }
            default:
            {
                throw new PropertyListFormatException(BuildTypeError(bytes, offset, "NSObject"));
            }
        }
    }

    /// <summary>Reads the length of an object with a variable length, such as a string, data, array, set or dictionary.</summary>
    /// <param name="bytes">The property list data.</param>
    /// <param name="objInfo">Object information byte.</param>
    /// <param name="offset">Offset in the byte array at which the object is located.</param>
    /// <param name="lengthValue">The length of the object.</param>
    /// <param name="offsetValue">The offset, relative to the object, at which the content starts.</param>
    /// <exception cref="PropertyListFormatException">When the length is invalid or exceeds the supported range.</exception>
    void ReadLengthAndOffset(ReadOnlySpan<byte> bytes, int objInfo, int offset, out int lengthValue,
                             out int            offsetValue)
    {
        lengthValue = objInfo;
        offsetValue = 1;

        if(objInfo != 0xF) return;

        if(offset + 2L > offsetTableOffset)
            throw new PropertyListFormatException(BuildLengthError(offset, "length integer"));

        int intType = bytes[offset + 1];

        if((intType & 0xF0) >> 4 != 0x1)
        {
            Debug.WriteLine("BinaryPropertyListParser: Length integer has an unexpected type (" +
                            ((intType & 0xF0) >> 4)                                             +
                            "). Attempting to parse anyway...");
        }

        int intLength = 1 << (intType & 0x0F);
        offsetValue = 2 + intLength;

        ClaimObjectBytes(offset, offsetValue, "length integer");

        ReadOnlySpan<byte> lengthBytes = bytes.Slice(offset + 2, intLength);

        // Only the last 8 bytes can be significant for a length
        bool tooLarge = false;

        while(lengthBytes.Length > 8)
        {
            tooLarge    |= lengthBytes[0] != 0;
            lengthBytes =  lengthBytes.Slice(1);
        }

        ulong value = ReadUnsignedBigEndian(lengthBytes);

        if(tooLarge || value > int.MaxValue)
        {
            throw new PropertyListFormatException("The length integer at offset " +
                                                  offset                          +
                                                  " is negative or exceeds the maximum supported value.");
        }

        lengthValue = (int)value;
    }

    /// <summary>
    ///     Checks that an object, or a part of it, lies within the object data, and claims its bytes. Every object is
    ///     parsed only once, so objects claim more bytes than the object data has only if they overlap.
    /// </summary>
    /// <param name="offset">The offset at which the object data starts.</param>
    /// <param name="length">The length of the object data.</param>
    /// <param name="objectType">The type of object, for the error message.</param>
    /// <returns>The offset at which the object data ends.</returns>
    /// <exception cref="PropertyListFormatException">When the object extends beyond the object data or overlaps others.</exception>
    int ClaimObjectBytes(int offset, long length, string objectType)
    {
        long endOffset = offset + length;

        if(length < 0 || endOffset > offsetTableOffset)
            throw new PropertyListFormatException(BuildLengthError(offset, objectType));

        claimedObjectBytes += length;

        if(claimedObjectBytes > offsetTableOffset)
            throw new PropertyListFormatException("The binary property list contains objects that overlap.");

        return (int)endOffset;
    }

    static string BuildTypeError(ReadOnlySpan<byte> bytes, int offset, string objectType) =>
        $"The {objectType} at offset {offset} has an unknown or unsupported type (0x{bytes[offset]:x2})";

    static string BuildLengthError(int offset, string objectType) =>
        $"The length of the {objectType} at offset {offset} is larger than the amount of available data.";

    /// <summary>
    ///     Calculates the length in bytes of a UTF-8 string from its number of characters. If the string is not
    ///     well-formed UTF-8, the number of characters is used as its length in bytes.
    /// </summary>
    /// <returns>The UTF-8 string length in bytes.</returns>
    /// <param name="bytes">Array containing the UTF-8 string.</param>
    /// <param name="offset">Offset in the array where the UTF-8 string resides.</param>
    /// <param name="numCharacters">How many UTF-8 characters are in the string.</param>
    int CalculateUtf8StringLength(ReadOnlySpan<byte> bytes, int offset, int numCharacters)
    {
        int length = 0;

        for(int i = 0; i < numCharacters; i++)
        {
            long tempOffset = (long)offset + length;

            // Invalid UTF-8 string
            if(tempOffset >= offsetTableOffset) return numCharacters;

            int leadByte = bytes[(int)tempOffset];

            if(leadByte < 0x80)
            {
                length++;

                continue;
            }

            // Well-formed UTF-8 byte sequences, see table 3-7 of the Unicode standard
            int n;

            if(leadByte is >= 0xC2 and <= 0xDF)
                n = 1;
            else if(leadByte is >= 0xE0 and <= 0xEF)
                n = 2;
            else if(leadByte is >= 0xF0 and <= 0xF4)
                n = 3;
            else

                // Continuation byte, overlong encoding (C0, C1) or beyond U+10FFFF (F5..FF), fall back
                return numCharacters;

            // Invalid sequence, fall back
            if(!HasUtf8Sequence(bytes, (int)tempOffset, n)) return numCharacters;

            int secondByte = bytes[(int)tempOffset + 1];

            if(leadByte == 0xE0 && secondByte < 0xA0 || // overlong encoding
               leadByte == 0xED && secondByte > 0x9F || // UTF-16 surrogate
               leadByte == 0xF0 && secondByte < 0x90 || // overlong encoding
               leadByte == 0xF4 && secondByte > 0x8F)   // beyond U+10FFFF
                return numCharacters;

            length += n + 1;
        }

        return length;
    }

    bool HasUtf8Sequence(ReadOnlySpan<byte> bytes, int offset, int n)
    {
        for(int i = 1; i <= n; i++)
        {
            if(offset + i >= offsetTableOffset || (bytes[offset + i] & 0xC0) != 0x80) return false;
        }

        return true;
    }

    /// <summary>Parses an unsigned integer from a span.</summary>
    /// <returns>The byte array containing the unsigned integer.</returns>
    /// <param name="bytes">The unsigned integer represented by the given bytes.</param>
    public static long ParseUnsignedInt(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length <= 4) return ParseLong(bytes);

        return ParseLong(bytes) & 0xFFFFFFFFL;
    }

    /// <summary>Parses an unsigned integers from a byte array.</summary>
    /// <returns>The byte array containing the unsigned integer.</returns>
    /// <param name="bytes">The unsigned integer represented by the given bytes.</param>
    public static long ParseUnsignedInt(byte[] bytes) => ParseUnsignedInt(bytes.AsSpan());

    /// <summary>Parses a long from a (big-endian) byte array.</summary>
    /// <returns>The long integer represented by the given bytes.</returns>
    /// <param name="bytes">The bytes representing the long integer.</param>
    public static long ParseLong(ReadOnlySpan<byte> bytes)
    {
        if(bytes == null) throw new ArgumentNullException(nameof(bytes));

        if(bytes.Length == 0) throw new ArgumentOutOfRangeException(nameof(bytes));

        // https://opensource.apple.com/source/CF/CF-1153.18/CFBinaryPList.c,
        // __CFBinaryPlistCreateObjectFiltered, case kCFBinaryPlistMarkerInt:
        //
        // in format version '00', 1, 2, and 4-byte integers have to be interpreted as unsigned,
        // whereas 8-byte integers are signed (and 16-byte when available)
        // negative 1, 2, 4-byte integers are always emitted as 8 bytes in format '00'
        // integers are not required to be in the most compact possible representation,
        // but only the last 64 bits are significant currently
        switch(bytes.Length)
        {
            case 1:
                return bytes[0];

            case 2:
                return BinaryPrimitives.ReadUInt16BigEndian(bytes);

            case 4:
                return BinaryPrimitives.ReadUInt32BigEndian(bytes);

            // Transition from unsigned to signed
            case 8:
                return BinaryPrimitives.ReadInt64BigEndian(bytes);

            // Only the last 64 bits are significant currently
            case 16:
                return BinaryPrimitives.ReadInt64BigEndian(bytes.Slice(8));
        }

        if(bytes.Length >= 8) throw new ArgumentOutOfRangeException(nameof(bytes), $"Cannot read a byte span of length {bytes.Length}");

        // Compatibility with existing archives, including anything with a non-power-of-2
        // size and 16-byte values, and architectures that don't support unaligned access
        long value = 0;

        for(int i = 0; i < bytes.Length; i++) value = (value << 8) + bytes[i];

        return value;

        // Theoretically we could handle non-power-of-2 byte arrays larger than 8, with the code
        // above, and it appears the reference implementation does exactly that. But it seems to
        // be an extreme edge case.
    }

    /// <summary>Parses a double from a (big-endian) byte array.</summary>
    /// <returns>The double represented by the given bytes.</returns>
    /// <param name="bytes">The bytes representing the double.</param>
    public static double ParseDouble(ReadOnlySpan<byte> bytes)
    {
        if(bytes == null) throw new ArgumentNullException(nameof(bytes));

        return bytes.Length switch
               {
                   8 => BitConverter.Int64BitsToDouble(ParseLong(bytes)),
                   4 => BitConverter.ToSingle(BitConverter.GetBytes(ParseLong(bytes)), 0),
                   _ => throw new ArgumentException("bad byte array length " + bytes.Length)
               };
    }

    /// <summary>Copies a part of a byte array into a new array.</summary>
    /// <returns>The copied array.</returns>
    /// <param name="src">The source array.</param>
    /// <param name="startIndex">The index from which to start copying.</param>
    /// <param name="endIndex">The index until which to copy.</param>
    public static byte[] CopyOfRange(ReadOnlySpan<byte> src, int startIndex, int endIndex)
    {
        int length = endIndex - startIndex;

        if(length < 0) throw new ArgumentOutOfRangeException("startIndex (" + startIndex + ")" + " > endIndex (" + endIndex + ")");

        return src.Slice(startIndex, endIndex - startIndex).ToArray();
    }
}