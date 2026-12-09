using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

    [Theory]
    [InlineData(0xA, "NSArray")]
    [InlineData(0x4, "NSData")]
    [InlineData(0x5, "NSString")]
    [InlineData(0x6, "NSString")] // 2 * length would overflow an int
    [InlineData(0xC, "NSSet")]
    [InlineData(0xB, "NSSet")]
    [InlineData(0xD, "NSDictionary")]
    public void Parse_ValidatesLength(int typeNibble, string objectType)
    {
        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           BinaryPropertyListParser.Parse(BuildSingleObjectPlist(typeNibble,
                                                               Int4, HugePositive4)));

        Assert.Contains("length",   ex.Message);
        Assert.Contains(objectType, ex.Message);
    }

    [Fact]
    public void Parse_RejectsObjectOffsetThatExceedsIntegerRange()
    {
        // A boolean whose 4-byte entry in the offset table is 0xFFFFFFFF
        byte[] plist = new byte[9 + 4 + 32];
        Header.CopyTo(plist, 0);
        plist[8] = 0x08;
        WriteInt32BE(plist, 9, 0xFFFFFFFF);
        WriteSingleObjectTrailer(plist, 4, 1, 9);

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(plist));

        Assert.Contains("invalid object offset", ex.Message);
    }

    [Fact]
    public void Parse_RejectsObjectReferenceThatExceedsIntegerRange()
    {
        // An array with a single 4-byte object reference, which is 0x80000000
        byte[] plist = new byte[13 + 1 + 32];
        Header.CopyTo(plist, 0);
        plist[8] = 0xA1;
        WriteInt32BE(plist, 9, 0x80000000);
        plist[13] = 0x08; // offset table: object 0 lives at offset 8
        WriteSingleObjectTrailer(plist, 1, 4, 13);

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(plist));

        Assert.Contains("invalid object identifier", ex.Message);
    }

    [Theory]
    [InlineData(0x01)] // unknown simple object
    [InlineData(0x0C)] // URL with no base URL
    [InlineData(0x0D)] // URL with base URL
    [InlineData(0x0F)] // fill byte
    [InlineData(0x90)] // unused object type
    [InlineData(0xE0)] // unused object type
    [InlineData(0xF0)] // unused object type
    public void Parse_RejectsUnknownOrUnsupportedObjectTypes(byte marker)
    {
        byte[] plist = new byte[9 + 1 + 32];
        Header.CopyTo(plist, 0);
        plist[8] = marker;
        plist[9] = 0x08; // offset table: object 0 lives at offset 8
        WriteSingleObjectTrailer(plist, 1, 1, 9);

        Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(plist));
    }

    [Fact]
    public void Parse_RejectsNullDictionaryKey()
    {
        // A dictionary with one entry, whose key is the null object and whose value is false
        byte[] plist =
        [
            .. Header, 0xD1, 0x01, 0x02, 0x00, 0x08,
            0x08, 0x0B, 0x0C, // offset table
            0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 13
        ];

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(plist));

        Assert.Contains("NULL", ex.Message);
    }

    [Fact]
    public void Parse_RejectsExcessivelyNestedStructures() =>
        Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(BuildDeeplyNestedArrayPlist(500_000)));

    [Fact]
    public void Parse_AllowsDeeplyNestedStructuresWithinLimit()
    {
        // A legitimately (but deeply) nested structure well within the depth limit must still parse.
        NSObject root = BinaryPropertyListParser.Parse(BuildDeeplyNestedArrayPlist(400));

        int      depth   = 0;
        NSObject current = root;

        while(current is NSArray array)
        {
            depth++;
            current = array[0];
        }

        Assert.Equal(400,                depth);
        Assert.Equal(new NSNumber(false), current);
    }

    static byte[] BuildDeeplyNestedArrayPlist(int depth)
    {
        const int objectRefSize     = 4;
        const int offsetSize        = 4;
        const int headerLength      = 8;
        const int arrayLength       = 1 + objectRefSize; // marker byte + one reference
        int       numObjects        = depth + 1;         // depth arrays + terminal
        int       offsetTableOffset = headerLength + depth * arrayLength + 1; // +1 for terminal object
        int       totalLength       = offsetTableOffset + numObjects * offsetSize + 32;

        byte[] data = new byte[totalLength];
        Header.CopyTo(data, 0);

        int pos = headerLength;

        for(int i = 0; i < depth; i++)
        {
            data[pos] = 0xA1; // NSArray with a single element
            WriteInt32BE(data, pos + 1, (uint)(i + 1)); // reference to the next object
            pos += arrayLength;
        }

        data[pos] = 0x08; // terminal 'false' boolean

        int tablePos = offsetTableOffset;

        for(int i = 0; i < depth; i++)
        {
            WriteInt32BE(data, tablePos, (uint)(headerLength + i * arrayLength));
            tablePos += offsetSize;
        }

        WriteInt32BE(data, tablePos, (uint)(headerLength + depth * arrayLength)); // offset of the terminal object

        int trailer = totalLength - 32;
        data[trailer + 6] = offsetSize;
        data[trailer + 7] = objectRefSize;
        WriteInt32BE(data, trailer + 12, (uint)numObjects);        // numObjects (low 32 bits)
        WriteInt32BE(data, trailer + 28, (uint)offsetTableOffset); // offsetTableOffset (low 32 bits)

        return data;
    }

    [Fact]
    public void Parse_ValidatesUtf8StringLength() =>
        Assert.Throws<PropertyListFormatException>(() =>
                                                       BinaryPropertyListParser.Parse(BuildSingleObjectPlist(0x7, Int4,
                                                           HugePositive4)));

    [Fact]
    public void Parse_CanParseUtf8StringWithThreeAndFourByteCharacters()
    {
        // The first and last code point of every well-formed byte sequence range (U+0080, U+07FF, U+0800, U+D7FF,
        // U+E000, U+FFFF, U+10000, U+10FFFF), followed by a byte that is not part of the string
        const string text = "a\u0080\u07FF\u0800\uD7FF\uE000\uFFFF\uD800\uDC00\uDBFF\uDFFF";
        int codePoints = text.Count(c => !char.IsLowSurrogate(c));

        byte[] plist = BuildSingleObjectPlist(0x7, [0x10], [(byte)codePoints], Encoding.UTF8.GetBytes(text + "Z"));

        Assert.Equal(text, BinaryPropertyListParser.Parse(plist).ToString());
    }

    public static IEnumerable<object[]> IllFormedUtf8Sequences() =>
    [
        [new byte[] { 0xC0, 0x80 }],             // overlong encoding of U+0000
        [new byte[] { 0xE0, 0x9F, 0xBF }],       // overlong encoding of U+07FF
        [new byte[] { 0xED, 0xA0, 0x80 }],       // UTF-16 surrogate U+D800
        [new byte[] { 0xF0, 0x8F, 0xBF, 0xBF }], // overlong encoding of U+FFFF
        [new byte[] { 0xF4, 0x90, 0x80, 0x80 }], // U+110000
        [new byte[] { 0xF5, 0x80, 0x80, 0x80 }]  // lead byte beyond U+10FFFF
    ];

    [Theory]
    [MemberData(nameof(IllFormedUtf8Sequences))]
    public void Parse_UsesDeclaredLengthAsByteLengthForIllFormedUtf8String(byte[] sequence)
    {
        byte[] plist = BuildSingleObjectPlist(0x7, [0x10], [1], sequence);

        // Only the lead byte is read, which is decoded as the replacement character
        Assert.Equal("\uFFFD", BinaryPropertyListParser.Parse(plist).ToString());
    }

    static void WriteSingleObjectTrailer(byte[] data, int offsetSize, int objectRefSize, int offsetTableOffset)
    {
        int trailer = data.Length - 32;
        data[trailer + 6]  = (byte)offsetSize;
        data[trailer + 7]  = (byte)objectRefSize;
        data[trailer + 15] = 0x01;                    // numObjects = 1
        data[trailer + 31] = (byte)offsetTableOffset; // offsetTableOffset (fits in a single byte here)
    }

    static void WriteInt32BE(byte[] data, int offset, uint value)
    {
        data[offset]     = (byte)(value >> 24);
        data[offset + 1] = (byte)(value >> 16);
        data[offset + 2] = (byte)(value >> 8);
        data[offset + 3] = (byte)value;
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
