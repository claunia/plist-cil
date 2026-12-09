using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class BinaryPropertyListParserTests
{
    [Theory]
    [InlineData(new byte[]
                {
                    0x08
                },
                0x08)]
    [InlineData(new byte[]
                {
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x07
                },
                7)]
    [InlineData(new byte[]
                {
                    0x00, 0x0e, 0x47, 0x7b
                },
                0x00000000000e477b)]
    public void ParseUnsignedIntTest(byte[] binaryValue, int expectedValue) =>
        Assert.Equal(expectedValue, BinaryPropertyListParser.ParseUnsignedInt(binaryValue));

    [Theory]
    [InlineData(new byte[]
                {
                    0x57
                },
                0x57)]
    [InlineData(new byte[]
                {
                    0x12, 0x34
                },
                0x1234)]
    [InlineData(new byte[]
                {
                    0x12, 0x34, 0x56
                },
                0x123456)]
    [InlineData(new byte[]
                {
                    0x40, 0x2d, 0xf8, 0x4d
                },
                0x402df84d)]
    [InlineData(new byte[]
                {
                    0x12, 0x34, 0x56, 0x78, 0x9a
                },
                0x123456789a)]
    [InlineData(new byte[]
                {
                    0x12, 0x34, 0x56, 0x78, 0x9a, 0xbc
                },
                0x123456789abc)]
    [InlineData(new byte[]
                {
                    0x12, 0x34, 0x56, 0x78, 0x9a, 0xbc, 0xde
                },
                0x123456789abcde)]
    [InlineData(new byte[]
                {
                    0x41, 0xb4, 0x83, 0x98, 0x2a, 0x00, 0x00, 0x00
                },
                0x41b483982a000000)]
    [InlineData(new byte[]
                {
                    0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xfc, 0x19
                },
                unchecked((long)0xfffffffffffffc19))]
    [InlineData(new byte[]
                {
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xfc, 0x19
                },
                unchecked((long)0xfffffffffffffc19))]
    public void ParseLongTest(byte[] binaryValue, long expectedValue) =>
        Assert.Equal(expectedValue, BinaryPropertyListParser.ParseLong(binaryValue));

    [Theory]
    [InlineData(new byte[]
                {
                    0x41, 0xb4, 0x83, 0x98, 0x2a, 0x00, 0x00, 0x00
                },
                344168490)]
    [InlineData(new byte[]
                {
                    0x40, 0x09, 0x21, 0xf9, 0xf0, 0x1b, 0x86, 0x6e
                },
                3.14159)]
    [InlineData(new byte[]
                {
                    0x40, 0x2d, 0xf8, 0x4d
                },
                2.71828007698059)]
    public void ParseDoubleTest(byte[] binaryValue, double expectedValue) =>
        Assert.Equal(expectedValue, BinaryPropertyListParser.ParseDouble(binaryValue), 14);

    static readonly byte[] Header = "bplist00"u8.ToArray();
    static readonly byte[] Int4   = [0x12];
    static readonly byte[] Int8   = [0x13];

    static readonly byte[] HugePositive4 = [0x7F, 0xFF, 0xFF, 0xF0];
    static readonly byte[] Negative4     = [0x80, 0x00, 0x00, 0x00];
    static readonly byte[] Negative8     = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];

    [Theory]
    [InlineData(0xA)]
    [InlineData(0xB)]
    [InlineData(0xC)]
    [InlineData(0xD)]
    public void Parse_RejectsNegativeContainerLength(int typeNibble) =>
        Assert.Throws<PropertyListFormatException>(() =>
                                                       BinaryPropertyListParser.Parse(BuildSingleObjectPlist(typeNibble,
                                                           Int4, Negative4)));

    [Theory]
    [InlineData(0x4)]
    [InlineData(0x5)]
    public void Parse_RejectsNegativeDataOrStringLength(int typeNibble) =>
        Assert.Throws<PropertyListFormatException>(() =>
                                                       BinaryPropertyListParser.Parse(BuildSingleObjectPlist(typeNibble,
                                                           Int8, Negative8)));

    [Fact]
    public void Parse_RejectsLengthThatExceedsIntegerRange()
    {
        // A 16 byte length whose significant bytes are zero, but which has bits set in its upper 8 bytes
        byte[] length = new byte[16];
        length[0]  = 0x01;
        length[15] = 0x04;

        Assert.Throws<PropertyListFormatException>(() =>
                                                       BinaryPropertyListParser.Parse(BuildSingleObjectPlist(0x4,
                                                           [0x14], length)));
    }

    [Theory]
    [InlineData(0x10, 1)]
    [InlineData(0x11, 2)]
    [InlineData(0x12, 4)]
    [InlineData(0x13, 8)]
    [InlineData(0x14, 16)]
    public void Parse_ReadsLengthIntegersOfAnySize(byte lengthMarker, int lengthSize)
    {
        // 16 bytes of data, whose length is not encoded in the most compact form
        byte[] length = new byte[lengthSize];
        length[lengthSize - 1] = 16;
        byte[] content = new byte[16];

        for(int i = 0; i < content.Length; i++) content[i] = (byte)i;

        var data = (NSData)BinaryPropertyListParser.Parse(BuildSingleObjectPlist(0x4, [lengthMarker], length,
                                                              content));

        Assert.Equal(content, data.Bytes);
    }

    static byte[] BuildSingleObjectPlist(int typeNibble, byte[] lengthMarker, byte[] lengthValue) =>

        // 16 bytes of padding, so a plausible data region exists
        BuildSingleObjectPlist(typeNibble, lengthMarker, lengthValue, new byte[16]);

    static byte[] BuildSingleObjectPlist(int    typeNibble, byte[] lengthMarker, byte[] lengthValue,
                                         byte[] content)
    {
        var bos = new MemoryStream();
        bos.Write(Header, 0, Header.Length);                // header (offsets 0..7)
        bos.WriteByte((byte)(typeNibble << 4 | 0x0F));     // object marker with extended length (offset 8)
        bos.Write(lengthMarker, 0, lengthMarker.Length);    // integer type marker for the length
        bos.Write(lengthValue,  0, lengthValue.Length);     // the declared length
        bos.Write(content,      0, content.Length);
        int offsetTableOffset = (int)bos.Length;
        bos.WriteByte(0x08); // offset table: object 0 lives at offset 8
        byte[] trailer = new byte[32];
        trailer[6]  = 0x01;                    // offsetSize
        trailer[7]  = 0x01;                    // objectRefSize
        trailer[15] = 0x01;                    // numObjects = 1
        trailer[31] = (byte)offsetTableOffset; // offsetTableOffset (fits in a single byte here)
        bos.Write(trailer, 0, trailer.Length);

        return bos.ToArray();
    }
}
