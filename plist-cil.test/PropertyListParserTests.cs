using System;
using System.Collections.Generic;
using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class PropertyListParserTests
{
    static void ParseEmptyStreamTestDelegate()
    {
        using var stream = new MemoryStream();

        PropertyListParser.Parse(stream);
    }

    [Fact]
    public static void ParseEmptyStreamTest() =>
        Assert.Throws<PropertyListFormatException>(ParseEmptyStreamTestDelegate);

    [Theory]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF })]
    [InlineData(new byte[] { 0xFE, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xFE })]
    [InlineData(new byte[] { 0x00, 0x00, 0xFE, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00 })]
    public void Parse_RejectsFileThatOnlyContainsByteOrderMarkAndWhitespace(byte[] bytes) =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(bytes));

    static NSDictionary SmallDictionary() => new()
    {
        { "a", new NSString("b") }
    };

    static NSDictionary LargeDictionary()
    {
        var dict = new NSDictionary();

        for(int i = 0; i < 100; i++) dict.Add("key" + i, new NSString(new string('x', 100)));

        return dict;
    }

    public static IEnumerable<object[]> Writers() =>
    [
        [new Action<NSDictionary, FileInfo>(XmlPropertyListWriter.Write)],
        [new Action<NSDictionary, FileInfo>(BinaryPropertyListWriter.Write)],
        [new Action<NSDictionary, FileInfo>(ASCIIPropertyListWriter.Write)],
        [new Action<NSDictionary, FileInfo>(ASCIIPropertyListWriter.WriteGnuStep)],
#pragma warning disable CS0618 // The obsolete methods must keep working
        [new Action<NSDictionary, FileInfo>(PropertyListParser.SaveAsXml)],
        [new Action<NSDictionary, FileInfo>(PropertyListParser.SaveAsBinary)],
        [new Action<NSDictionary, FileInfo>(PropertyListParser.SaveAsASCII)],
        [new Action<NSDictionary, FileInfo>(PropertyListParser.SaveAsGnuStepASCII)],
        [new Action<NSDictionary, FileInfo>((root, file) => BinaryPropertyListWriter.Write(file, root))]
#pragma warning restore CS0618
    ];

    [Theory]
    [MemberData(nameof(Writers))]
    public void Save_OverwritesLongerFileCompletely(Action<NSDictionary, FileInfo> save)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            save(LargeDictionary(), new FileInfo(path));
            long largeLength = new FileInfo(path).Length;

            save(SmallDictionary(), new FileInfo(path));

            Assert.True(new FileInfo(path).Length < largeLength);
            Assert.Equal(SmallDictionary(), PropertyListParser.Parse(new FileInfo(path)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SaveAsXml_WritesNoByteOrderMark()
    {
        using var stream = new MemoryStream();

        XmlPropertyListWriter.Write(SmallDictionary(), stream);

        Assert.Equal((byte)'<', stream.ToArray()[0]);
    }

    public static IEnumerable<object[]> FileParsers() =>
    [
        [new Func<FileInfo, NSObject>(ASCIIPropertyListParser.Parse), "test-files/test1-ascii.plist"],
        [new Func<FileInfo, NSObject>(BinaryPropertyListParser.Parse), "test-files/test1-binary.plist"],
        [new Func<FileInfo, NSObject>(XmlPropertyListParser.Parse), "test-files/test1.plist"],
        [new Func<FileInfo, NSObject>(PropertyListParser.Parse), "test-files/test1.plist"]
    ];

    [Theory]
    [MemberData(nameof(FileParsers))]
    public void Parse_ClosesTheFile(Func<FileInfo, NSObject> parse, string fileName)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            File.Copy(fileName, path);
            parse(new FileInfo(path));

            using FileStream exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Converter_ConvertsBetweenAllFormats()
    {
        string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            var source = new FileInfo("test-files/test1.plist");
            var binary = new FileInfo(Path.Combine(dir, "sub", "binary.plist"));
            var ascii  = new FileInfo(Path.Combine(dir, "ascii.plist"));
            var gnu    = new FileInfo(Path.Combine(dir, "gnustep.plist"));
            var xml    = new FileInfo(Path.Combine(dir, "xml.plist"));

            PropertyListConverter.ConvertToBinary(source, binary);
            PropertyListConverter.ConvertToGnuStepASCII(binary, gnu);
            PropertyListConverter.ConvertToXml(gnu, xml);
            PropertyListConverter.ConvertToASCII(xml, ascii);

            NSObject expected = PropertyListParser.Parse(source);
            Assert.Equal(expected, PropertyListParser.Parse(binary));
            Assert.Equal(expected, PropertyListParser.Parse(gnu));
            Assert.Equal(expected, PropertyListParser.Parse(xml));
        }
        finally
        {
            if(Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Writers_RejectNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => XmlPropertyListWriter.Write(null, new MemoryStream()));
        Assert.Throws<ArgumentNullException>(() => XmlPropertyListWriter.Write(new NSString("a"), (Stream)null));
        Assert.Throws<ArgumentNullException>(() => BinaryPropertyListWriter.Write(null, new MemoryStream()));
        Assert.Throws<ArgumentNullException>(() => ASCIIPropertyListWriter.Write((NSArray)null, new FileInfo("x")));
    }
}
