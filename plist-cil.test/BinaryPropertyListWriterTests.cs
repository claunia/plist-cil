using System;
using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class BinaryPropertyListWriterTests
{
    [Fact]
    public void Roundtrip2Test()
    {
        byte[]   data = File.ReadAllBytes("test-files/plist2.bin");
        NSObject root = PropertyListParser.Parse(data);

        using var actualOutput = new MemoryStream();

        using Stream expectedOutput = File.OpenRead("test-files/plist2.bin");

        using var validatingStream = new ValidatingStream(actualOutput, expectedOutput);

        var writer = new BinaryPropertyListWriter(validatingStream)
        {
            ReuseObjectIds = false
        };

        writer.Write(root);
    }

    [Fact]
    public void Roundtrip3Test()
    {
        byte[]   data = File.ReadAllBytes("test-files/plist3.bin");
        NSObject root = PropertyListParser.Parse(data);

        using var actualOutput = new MemoryStream();

        using Stream expectedOutput = File.OpenRead("test-files/plist3.bin");

        using var validatingStream = new ValidatingStream(actualOutput, expectedOutput);

        var writer = new BinaryPropertyListWriter(validatingStream)
        {
            ReuseObjectIds = false
        };

        writer.Write(root);
    }

    [Fact]
    public void Roundtrip4Test()
    {
        byte[]   data = File.ReadAllBytes("test-files/plist4.bin");
        NSObject root = PropertyListParser.Parse(data);

        using var actualOutput = new MemoryStream();

        using Stream expectedOutput = File.OpenRead("test-files/plist4.bin");

        using var validatingStream = new ValidatingStream(actualOutput, expectedOutput);

        var writer = new BinaryPropertyListWriter(validatingStream)
        {
            ReuseObjectIds = false
        };

        writer.Write(root);
    }

    [Fact]
    public void RoundtripTest()
    {
        byte[]   data = File.ReadAllBytes("test-files/plist.bin");
        NSObject root = PropertyListParser.Parse(data);

        using var actualOutput = new MemoryStream();

        using Stream expectedOutput = File.OpenRead("test-files/plist.bin");

        using var validatingStream = new ValidatingStream(actualOutput, expectedOutput);

        var writer = new BinaryPropertyListWriter(validatingStream)
        {
            ReuseObjectIds = false
        };

        writer.Write(root);
    }

    static long NumberOfObjects(byte[] bytes) =>
        System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(bytes.AsSpan(bytes.Length - 24, 8));

    /// <summary>
    ///     Equal containers are written separately, like Core Foundation does. Equal strings are written once per
    ///     instance, as Apple's writer does.
    /// </summary>
    [Fact]
    public void Write_DoesNotMergeEqualContainers()
    {
        var root = new NSArray(new NSArray(new NSString("x")), new NSArray(new NSString("x")));

        byte[] bytes = BinaryPropertyListWriter.WriteToArray(root);

        // root, two arrays, two strings
        Assert.Equal(5,    NumberOfObjects(bytes));
        Assert.Equal(root, BinaryPropertyListParser.Parse(bytes));
    }

    /// <summary>
    ///     A container that occurs many times in the tree is written once. Without that, this tree of 2^40 paths would
    ///     never finish writing.
    /// </summary>
    [Fact]
    public void Write_WritesASharedContainerOnce()
    {
        var level = new NSArray(new NSString("leaf"));

        for(int i = 0; i < 40; i++) level = new NSArray(level, level);

        byte[] bytes = BinaryPropertyListWriter.WriteToArray(level);

        Assert.Equal(42, NumberOfObjects(bytes));
    }

    /// <summary>Sets and the null object need version 1.0 of the binary format, which is not written yet.</summary>
    [Fact]
    public void Write_RejectsSetsAndNullValues()
    {
        NSObject[] roots =
        [
            new NSSet(new NSString("x")), new NSArray(new NSString("x"), new NSSet()), new NSArray(new NSObject[1])
        ];

        foreach(NSObject root in roots)
        {
            IOException ex = Assert.Throws<IOException>(() => BinaryPropertyListWriter.WriteToArray(root));
            Assert.Contains("v1.0", ex.Message);
        }
    }

    [Fact]
    public void Write_CyclicContainerDoesNotRecurseEndlessly()
    {
        var array = new NSArray(new NSString("x"));
        array.Add(array);

        byte[] bytes = BinaryPropertyListWriter.WriteToArray(array);

        Assert.Equal(2, NumberOfObjects(bytes));
        Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(bytes));
    }
}
