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
using System.IO;
using System.Text;

namespace Claunia.PropertyList;

/// <summary>
///     This class provides methods to parse property lists. It can handle files, input streams and byte arrays. All
///     known property list formats are supported. This class also provides methods to save and convert property lists.
/// </summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public static class PropertyListParser
{
    /// <summary>The maximum depth to which arrays, dictionaries and sets may be nested in a parsed property list.</summary>
    internal const int MAX_NESTING_DEPTH = 512;

    internal const string NESTING_DEPTH_EXCEEDED_MESSAGE =
        "The nesting depth of the property list exceeds the maximum supported depth of 512.";

    const int TYPE_XML           = 0;
    const int TYPE_BINARY        = 1;
    const int TYPE_ASCII         = 2;
    const int TYPE_ERROR_BLANK   = 10;
    const int TYPE_ERROR_UNKNOWN = 11;

    /// <summary>Determines the type of a property list by means of the first characters of its text.</summary>
    /// <returns>The type of the property list</returns>
    /// <param name="dataBeginning">The first characters of the property list.</param>
    static int DetermineTypeExact(string dataBeginning)
    {
        dataBeginning = dataBeginning.TrimStart(' ', '\t', '\r', '\n', '\f', '\uFEFF');

        if(dataBeginning.Length == 0) return TYPE_ERROR_BLANK;

        if(dataBeginning[0] == '(' || dataBeginning[0] == '{' || dataBeginning[0] == '/') return TYPE_ASCII;

        if(dataBeginning[0] == '<') return TYPE_XML;

        return TYPE_ERROR_UNKNOWN;
    }

    /// <summary>Determines the type of a property list by means of the first bytes of its data</summary>
    /// <returns>The type of the property list</returns>
    /// <param name="bytes">The property list data.</param>
    /// <param name="encoding">The text encoding of an ASCII or XML property list.</param>
    static int DetermineType(ReadOnlySpan<byte> bytes, out Encoding encoding)
    {
        encoding = null;

        if(bytes.Length == 0) return TYPE_ERROR_BLANK;

        if(bytes.Length >= 6   &&
           bytes[0]     == 'b' &&
           bytes[1]     == 'p' &&
           bytes[2]     == 'l' &&
           bytes[3]     == 'i' &&
           bytes[4]     == 's' &&
           bytes[5]     == 't')
            return TYPE_BINARY;

        encoding = DetectEncoding(bytes, out int bomLength) ?? new UTF8Encoding(false);

        // Text property lists may start with whitespace, so look further than the first characters
        ReadOnlySpan<byte> beginning = bytes.Slice(bomLength, Math.Min(bytes.Length - bomLength, 1024));
        string             text      = encoding.GetString(beginning.ToArray());

        int type = DetermineTypeExact(text);

        // A file that contains only whitespace beyond what was looked at
        if(type == TYPE_ERROR_BLANK && bytes.Length - bomLength > beginning.Length)
            type = DetermineTypeExact(encoding.GetString(bytes.Slice(bomLength).ToArray()));

        return type;
    }

    /// <summary>
    ///     Detects the Unicode encoding of a text property list from its byte order mark or, without one, from the
    ///     null bytes of its first character, like XML does.
    /// </summary>
    /// <param name="bytes">The property list data.</param>
    /// <param name="bomLength">The length of the byte order mark, or 0 if there is none.</param>
    /// <returns>The encoding, or <c>null</c> if it is not one that could be detected, which means UTF-8.</returns>
    internal static Encoding DetectEncoding(ReadOnlySpan<byte> bytes, out int bomLength)
    {
        bomLength = 0;

        if(bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
        {
            bomLength = 4;

            return new UTF32Encoding(true, false);
        }

        if(bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
        {
            bomLength = 4;

            return new UTF32Encoding(false, false);
        }

        if(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bomLength = 3;

            return new UTF8Encoding(false);
        }

        if(bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            bomLength = 2;

            return new UnicodeEncoding(true, false);
        }

        if(bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            bomLength = 2;

            return new UnicodeEncoding(false, false);
        }

        // Without byte order mark, the first character of a property list is ASCII
        if(bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0x00 && bytes[3] != 0x00)
            return new UTF32Encoding(true, false);

        if(bytes.Length >= 4 && bytes[0] != 0x00 && bytes[1] == 0x00 && bytes[2] == 0x00 && bytes[3] == 0x00)
            return new UTF32Encoding(false, false);

        if(bytes.Length >= 2 && bytes[0] == 0x00 && bytes[1] != 0x00) return new UnicodeEncoding(true, false);

        if(bytes.Length >= 2 && bytes[0] != 0x00 && bytes[1] == 0x00) return new UnicodeEncoding(false, false);

        return null;
    }

    /// <summary>Set up preprocessing functions for plist values.</summary>
    /// <param name="preprocessor">A function that preprocesses the passed string and returns the adjusted value.</param>
    /// <param name="type">The type of value preprocessor to use.</param>
    public static void SetValuePreprocessor<T>(Func<T, T> preprocessor, ValuePreprocessor.Type type) =>
        ValuePreprocessor.Set(preprocessor, type);

    /// <summary>Reads all bytes from an Stream and stores them in an array, up to a maximum count.</summary>
    /// <param name="fs">The Stream pointing to the data that should be stored in the array.</param>
    internal static byte[] ReadAll(Stream fs)
    {
        using var outputStream = new MemoryStream();

        fs.CopyTo(outputStream);

        return outputStream.ToArray();
    }

    /// <summary>Parses a property list from a file.</summary>
    /// <param name="filePath">Path to the property list file.</param>
    /// <returns>The root object in the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(string filePath) => Parse(new FileInfo(filePath));

    /// <summary>Parses a property list from a file.</summary>
    /// <param name="f">The property list file.</param>
    /// <returns>The root object in the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(FileInfo f)
    {
        using FileStream fis = f.OpenRead();

        return Parse(fis);
    }

    /// <summary>Parses a property list from a byte array.</summary>
    /// <param name="bytes">The property list data as a byte array.</param>
    /// <returns>The root object in the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(byte[] bytes)
    {
        switch(DetermineType(bytes, out Encoding encoding))
        {
            case TYPE_BINARY:
                return BinaryPropertyListParser.Parse(bytes);
            case TYPE_XML:
                return XmlPropertyListParser.Parse(bytes);
            case TYPE_ASCII:
                return ASCIIPropertyListParser.Parse(bytes, encoding);
            default:
                throw new PropertyListFormatException("The given data is not a property list of a supported format.");
        }
    }

    /// <summary>Parses a property list from a byte array.</summary>
    /// <param name="bytes">The property list data as a byte array.</param>
    /// <param name="offset">The length of the property list.</param>
    /// <param name="count">The offset at which to start reading the property list.</param>
    /// <returns>The root object in the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(byte[] bytes, int offset, int length) => Parse(bytes.AsSpan(offset, length));

    /// <summary>Parses a property list from a byte span.</summary>
    /// <param name="bytes">The property list data as a byte array.</param>
    /// <returns>The root object in the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(ReadOnlySpan<byte> bytes)
    {
        switch(DetermineType(bytes, out Encoding encoding))
        {
            case TYPE_BINARY:
                return BinaryPropertyListParser.Parse(bytes);
            case TYPE_XML:
                return XmlPropertyListParser.Parse(bytes.ToArray());
            case TYPE_ASCII:
                return ASCIIPropertyListParser.Parse(bytes, encoding);
            default:
                throw new PropertyListFormatException("The given data is not a property list of a supported format.");
        }
    }

    /// <summary>Parses a property list from an Stream.</summary>
    /// <param name="fs">The Stream delivering the property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(Stream fs) => Parse(ReadAll(fs));

    /// <summary>Saves a property list with the given object as root into a XML file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsXml(NSObject root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        // Use Create here -- to make sure that when the updated file is shorter than
        // the original file, no "obsolete" data is left at the end.
        using Stream fous = outFile.Open(FileMode.Create, FileAccess.ReadWrite);

        SaveAsXml(root, fous);
    }

    /// <summary>Saves a property list with the given object as root in XML format into an output stream.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outStream">The output stream.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsXml(NSObject root, Stream outStream)
    {
        using var w = new StreamWriter(outStream, Encoding.UTF8, 1024, true);

        w.Write(root.ToXmlPropertyList());
    }

    /// <summary>Converts a given property list file into the OS X and iOS XML format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToXml(FileInfo inFile, FileInfo outFile)
    {
        NSObject root = Parse(inFile);
        SaveAsXml(root, outFile);
    }

    /// <summary>Saves a property list with the given object as root into a binary file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsBinary(NSObject root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        BinaryPropertyListWriter.Write(outFile, root);
    }

    /// <summary>Saves a property list with the given object as root in binary format into an output stream.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outStream">The output stream.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsBinary(NSObject root, Stream outStream) => BinaryPropertyListWriter.Write(outStream, root);

    /// <summary>Converts a given property list file into the OS X and iOS binary format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToBinary(FileInfo inFile, FileInfo outFile)
    {
        NSObject root = Parse(inFile);
        SaveAsBinary(root, outFile);
    }

    /// <summary>Saves a property list with the given object as root into a ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsASCII(NSDictionary root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        using Stream fous = outFile.Open(FileMode.OpenOrCreate, FileAccess.ReadWrite);

        using var w = new StreamWriter(fous, Encoding.ASCII);

        w.Write(root.ToASCIIPropertyList());
    }

    /// <summary>Saves a property list with the given object as root into a ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsASCII(NSArray root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        using Stream fous = outFile.Open(FileMode.OpenOrCreate, FileAccess.ReadWrite);

        using var w = new StreamWriter(fous, Encoding.ASCII);

        w.Write(root.ToASCIIPropertyList());
    }

    /// <summary>Converts a given property list file into ASCII format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToASCII(FileInfo inFile, FileInfo outFile)
    {
        NSObject root = Parse(inFile);

        if(root is NSDictionary dictionary)
            SaveAsASCII(dictionary, outFile);
        else if(root is NSArray array)
            SaveAsASCII(array, outFile);
        else
        {
            throw new PropertyListFormatException("The root of the given input property list " +
                                                  "is neither a Dictionary nor an Array!");
        }
    }

    /// <summary>Saves a property list with the given object as root into a GnuStep ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsGnuStepASCII(NSDictionary root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        using Stream fous = outFile.Open(FileMode.OpenOrCreate, FileAccess.ReadWrite);

        using var w = new StreamWriter(fous, Encoding.ASCII);

        w.Write(root.ToGnuStepASCIIPropertyList());
    }

    /// <summary>Saves a property list with the given object as root into a GnuStep ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void SaveAsGnuStepASCII(NSArray root, FileInfo outFile)
    {
        string parent = outFile.DirectoryName;

        if(!Directory.Exists(parent)) Directory.CreateDirectory(parent);

        using Stream fous = outFile.Open(FileMode.OpenOrCreate, FileAccess.ReadWrite);

        using var w = new StreamWriter(fous, Encoding.ASCII);

        w.Write(root.ToGnuStepASCIIPropertyList());
    }

    /// <summary>Converts a given property list file into GnuStep ASCII format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToGnuStepASCII(FileInfo inFile, FileInfo outFile)
    {
        NSObject root = Parse(inFile);

        switch(root)
        {
            case NSDictionary dictionary:
                SaveAsGnuStepASCII(dictionary, outFile);

                break;
            case NSArray array:
                SaveAsGnuStepASCII(array, outFile);

                break;
            default:
                throw new PropertyListFormatException("The root of the given input property list " +
                                                      "is neither a Dictionary nor an Array!");
        }
    }
}