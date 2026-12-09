using System;
using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class UIDTests
{
    [Theory]
    [InlineData(new byte[]
    {
        0xAB
    })]
    [InlineData(new byte[]
    {
        0xAB, 0xCD
    })]
    [InlineData(new byte[]
    {
        0xAB, 0xCD, 0xEF, 0xFE
    })]
    [InlineData(new byte[]
    {
        0xAB, 0xCD, 0xEF, 0xFE, 0xFE, 0xEF, 0xCD, 0xAB
    })]
    public void UidFromArrayTest(byte[] array)
    {
        var uid = new UID(array);
        Assert.Equal(array, uid.Bytes);
    }

    [Fact]
    public void BinaryRoundTripTest()
    {
        var original = new UID(0xabcd);

        using var stream = new MemoryStream();

        BinaryPropertyListWriter.Write(stream, original);
        stream.Position = 0;
        var roundtrip = BinaryPropertyListParser.Parse(stream) as UID;
        Assert.Equal(original.Bytes, roundtrip.Bytes);
    }

    [Fact]
    public void ByteUidTest()
    {
        var uid = new UID(0xAB);

        Assert.Equal(new byte[]
                     {
                         0xAB
                     },
                     uid.Bytes);

        Assert.Equal(0xABu, uid.ToUInt64());
    }

    [Fact]
    public void IntUidTest()
    {
        var uid = new UID(0xABCDEF00);

        Assert.Equal(new byte[]
                     {
                         0xAB, 0xCD, 0xEF, 0x00
                     },
                     uid.Bytes);

        Assert.Equal(0xABCDEF00, uid.ToUInt64());
    }

    [Fact]
    public void LongUidTest()
    {
        var uid = new UID(0xABCDEF0000EFCDAB);

        Assert.Equal(new byte[]
                     {
                         0xAB, 0xCD, 0xEF, 0x00, 0x00, 0xEF, 0xCD, 0xAB
                     },
                     uid.Bytes);

        Assert.Equal(0xABCDEF0000EFCDAB, uid.ToUInt64());
    }

    [Fact]
    public void UIntUidTest()
    {
        var uid = new UID(0xABCDEF00u);

        Assert.Equal(new byte[]
                     {
                         0xAB, 0xCD, 0xEF, 0x00
                     },
                     uid.Bytes);

        Assert.Equal(0xABCDEF00u, uid.ToUInt64());
    }

    [Fact]
    public void ULongUidTest()
    {
        var uid = new UID(0xABCDEF0000EFCDABu);

        Assert.Equal(new byte[]
                     {
                         0xAB, 0xCD, 0xEF, 0x00, 0x00, 0xEF, 0xCD, 0xAB
                     },
                     uid.Bytes);

        Assert.Equal(0xABCDEF0000EFCDABu, uid.ToUInt64());
    }

    [Fact]
    public void UShortUidTest()
    {
        var uid = new UID(0xABCDu);

        Assert.Equal(new byte[]
                     {
                         0xAB, 0xCD
                     },
                     uid.Bytes);

        Assert.Equal(0xABCDu, uid.ToUInt64());
    }

    [Fact]
    public void XmlRoundTripTest()
    {
        var original = new UID(0xabcd);

        string plist = original.ToXmlPropertyList();

        // UIDs don't exist in XML property lists, but they are represented as dictionaries
        // for compability purposes
        var roundtrip = XmlPropertyListParser.ParseString(plist) as UID;
        Assert.Equal(0xabcdUL, roundtrip.ToUInt64());
    }

    [Fact]
    public void Init_ThrowsForMoreThan16Bytes()
    {
        Assert.Throws<ArgumentException>(() => new UID(new byte[17]));
        Assert.Throws<ArgumentException>(() => new UID(new byte[0]));
    }

    [Theory]
    [InlineData(1,  1)]
    [InlineData(2,  2)]
    [InlineData(3,  4)]
    [InlineData(4,  4)]
    [InlineData(5,  8)]
    [InlineData(7,  8)]
    [InlineData(8,  8)]
    [InlineData(9,  16)]
    [InlineData(15, 16)]
    [InlineData(16, 16)]
    public void Bytes_HaveTheSmallestSizeThatBinaryPropertyListsSupport(int length, int expectedLength)
    {
        byte[] data = new byte[length];
        data[0] = 0x01;

        var uid = new UID(data);

        Assert.Equal(expectedLength, uid.Bytes.Length);
        Assert.Equal(data,           uid.Bytes.AsSpan(expectedLength - length).ToArray());
    }

    [Fact]
    public void Uid128BitBinaryRoundTrip()
    {
        byte[] data = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x10];
        var    uid  = new UID(data);

        Assert.Equal(data, uid.Bytes);
        Assert.Throws<OverflowException>(() => uid.ToUInt64());
        Assert.Throws<InvalidOperationException>(() => new NSArray(uid).ToXmlPropertyList());

        var parsed = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWriter.WriteToArray(new NSArray(uid)));
        Assert.Equal(uid, parsed[0]);
    }

    [Fact]
    public void ThreeByteUidIsParsedFromBinary()
    {
        // An array with a UID of 3 bytes, as written by some tools
        byte[] plist =
        [
            .. "bplist00"u8.ToArray(), 0xA1, 0x01, 0x82, 0x01, 0x02, 0x03, 0x08, 0x0A,
            0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 14
        ];

        var array = (NSArray)BinaryPropertyListParser.Parse(plist);

        Assert.Equal(new UID(0x010203u), array[0]);
    }

    [Fact]
    public void UuidIsParsedFromBinaryAsUid()
    {
        // An array with a 16-byte UUID (marker 0x0E)
        byte[] plist =
        [
            .. "bplist00"u8.ToArray(), 0xA1, 0x01, 0x0E, 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88, 0x99,
            0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF, 0x08, 0x0A, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 27
        ];

        var array = (NSArray)BinaryPropertyListParser.Parse(plist);

        Assert.Equal(new UID(new byte[]
                     {
                         0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88, 0x99, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF
                     }), array[0]);
    }

    [Fact]
    public void CompareToAndEquals_WorkWith128BitUids()
    {
        var small = new UID(ulong.MaxValue);
        var large = new UID(new byte[] { 0x01, 0, 0, 0, 0, 0, 0, 0, 0 });

        Assert.True(small.CompareTo(large) < 0);
        Assert.True(large.CompareTo(small) > 0);
        Assert.NotEqual(small, large);
        Assert.Equal(large, new UID(new byte[] { 0x01, 0, 0, 0, 0, 0, 0, 0, 0 }));
    }
}
