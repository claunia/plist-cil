// plist-cil - An open source library to parse and generate property lists for .NET
// Copyright (C) 2015-2026 Natalia Portillo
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

using System.IO;
using System.Linq;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

/// <summary>Tests for binary property lists in which objects are referenced more than once.</summary>
public class BinaryPropertyListReferenceTests
{
    [Fact]
    public void SharedContainerReferencesAreParsedOnce()
    {
        // 2^30 objects if every reference was parsed again
        var root = (NSArray)BinaryPropertyListParser.Parse(SharedReferenceChain(30, 2));

        Assert.Same(root[0], root[1]);
        Assert.Same(((NSArray)root[0])[0], ((NSArray)root[0])[1]);
    }

    [Fact]
    public void RepeatedDictionaryAndSetReferencesShareOneObject()
    {
        int[] zero       = [0x10, 0];
        int[] key        = [0x51, 'k'];
        int[] dictionary = [0xD1, 1, 0]; // object 2: {k = 0}
        int[] set        = [0xC1, 0];    // object 3: {0}
        int[] array      = [0xA4, 2, 2, 3, 3];

        var parsed = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyList(zero, key, dictionary, set, array));

        Assert.Same(parsed[0], parsed[1]);
        Assert.Same(parsed[2], parsed[3]);
    }

    /// <summary>
    ///     Values are parsed once, but every reference gets its own instance, so that BinaryPropertyListWriter writes
    ///     them like Apple does.
    /// </summary>
    [Fact]
    public void RepeatedValueReferencesGetTheirOwnInstance()
    {
        int[] objectTable = [0x51, 'a', 0xA2, 0, 0]; // "a", array of IDs 0 and 0

        var array = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(objectTable, 8, 10));

        Assert.Equal(new NSString("a"), array[0]);
        Assert.Equal(array[0], array[1]);
        Assert.NotSame(array[0], array[1]);
    }

    /// <summary>Objects need not be stored in the order of their IDs, nor next to the IDs they share.</summary>
    [Fact]
    public void ObjectIdsWithTheSameOffsetShareOneObjectInAnyOrder()
    {
        int[] objectTable = [0x51, 'a', 0x51, 'b', 0xA4, 0, 1, 2, 3]; // "a", "b", array of IDs 0 to 3

        var array = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(objectTable, 10, 8, 10, 8,
                                                                  12));

        var a = new NSString("a");
        var b = new NSString("b");
        Assert.Equal(new NSArray(b, a, b, a), array);
    }

    [Fact]
    public void ObjectIdsWithTheSameContainerOffsetShareOneObject()
    {
        int[] objectTable = [0x10, 0, 0xA1, 0, 0xA2, 1, 2]; // zero, [zero], array of IDs 1 and 2

        var array = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(objectTable, 8, 10, 10,
                                                                  12));

        Assert.Same(array[0], array[1]);
    }

    /// <summary>Object IDs whose shared offset is invalid are rejected like a single one.</summary>
    [Fact]
    public void ObjectIdsWithTheSameInvalidOffsetAreRejected()
    {
        int[] objectTable = [0xA2, 0, 1]; // array of IDs 0 and 1, which both have the offset 0xFF

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(objectTable,
                                                               0xFF, 0xFF, 8)));

        Assert.Contains("invalid object offset for object 0", ex.Message);
    }

    /// <summary>A set parses each of its object references only once.</summary>
    [Fact]
    public void SetThatListsTheSameContainerTwiceIsAccepted()
    {
        int[] zero = [0x10, 0];
        int[] pair = [0xA2, 0, 0]; // [zero, zero]
        int[] set  = [0xC2, 1, 1]; // {pair, pair}

        var parsed = (NSSet)BinaryPropertyListParser.Parse(BinaryPropertyList(zero, pair, set));

        Assert.Equal(1, parsed.Count);
    }

    /// <summary>A set parses each object only once, also when it lists it under different object IDs.</summary>
    [Fact]
    public void SetThatListsAliasesOfTheSameContainerIsAccepted()
    {
        int[] objectTable = [0x10, 0, 0xA2, 0, 0, 0xC2, 1, 2]; // zero, pair [zero, zero], set {1, 2}

        var parsed = (NSSet)BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(objectTable, 8, 10, 10, 13));

        Assert.Equal(1, parsed.Count);
    }

    /// <summary>
    ///     An array that references itself under another object ID is a cycle.
    /// </summary>
    [Fact]
    public void ArrayThatReferencesAnAliasOfItselfIsCyclic()
    {
        int[] array = [0xAA, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]; // object 1: object 0 ten times

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           BinaryPropertyListParser.Parse(BinaryPropertyListWithOffsets(array,
                                                               8, 8)));

        Assert.Contains("cyclic", ex.Message);
    }

    [Fact]
    public void DictionaryThatContainsItselfIsCyclic()
    {
        int[] key        = [0x51, 'k'];
        int[] dictionary = [0xD1, 0, 1]; // object 1: {k = object 1}

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           BinaryPropertyListParser.Parse(BinaryPropertyList(key,
                                                               dictionary)));

        Assert.Contains("cyclic", ex.Message);
    }

    /// <summary>
    ///     Builds a binary property list with an integer as object 0 and a chain of arrays on top of it as objects 1 to
    ///     depth, each of which references the previous object the given number of times (at most 14). The given objects
    ///     follow the chain, and the last object is the root object.
    /// </summary>
    internal static byte[] SharedReferenceChain(int depth, int references, params int[][] moreObjects)
    {
        int[][] objects = new int[depth + 1 + moreObjects.Length][];
        objects[0] = [0x10, 0];

        for(int i = 1; i <= depth; i++)
        {
            objects[i]    = new int[references + 1];
            objects[i][0] = 0xA0 + references;

            for(int reference = 1; reference <= references; reference++) objects[i][reference] = i - 1;
        }

        moreObjects.CopyTo(objects, depth + 1);

        return BinaryPropertyList(objects);
    }

    /// <summary>
    ///     Builds a binary property list from the bytes of its objects, the last of which is the root object. Object
    ///     references and offsets take one byte each.
    /// </summary>
    internal static byte[] BinaryPropertyList(params int[][] objects)
    {
        int[] offsets = new int[objects.Length];
        offsets[0] = 8;

        for(int i = 1; i < objects.Length; i++) offsets[i] = offsets[i - 1] + objects[i - 1].Length;

        return BinaryPropertyListWithOffsets(objects.SelectMany(o => o).ToArray(), offsets);
    }

    /// <summary>
    ///     Builds a binary property list from the bytes of its object table and the offsets of its objects, so that
    ///     objects can share or overlap bytes. The object with the last offset is the root object. Object references and
    ///     offsets take one byte each.
    /// </summary>
    internal static byte[] BinaryPropertyListWithOffsets(int[] objectTable, params int[] offsets)
    {
        var output = new MemoryStream();
        output.Write("bplist00"u8.ToArray(), 0, 8);

        foreach(int objectByte in objectTable) output.WriteByte((byte)objectByte);

        int offsetTableOffset = (int)output.Length;

        foreach(int offset in offsets) output.WriteByte((byte)offset);

        byte[] trailer = new byte[32];
        trailer[6] = 1;
        trailer[7] = 1;
        WriteInt64BE(trailer, 8,  offsets.Length);
        WriteInt64BE(trailer, 16, offsets.Length - 1);
        WriteInt64BE(trailer, 24, offsetTableOffset);
        output.Write(trailer, 0, 32);

        return output.ToArray();
    }

    static void WriteInt64BE(byte[] data, int offset, long value)
    {
        for(int i = 7; i >= 0; i--)
        {
            data[offset + i] =   (byte)value;
            value            >>= 8;
        }
    }
}
