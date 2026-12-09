using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class NSNumberTests
{
    public static IEnumerable<object[]> SpanConstructorTestData() => new List<object[]>
    {
        // INTEGER values
        // 0
        new object[]
        {
            new byte[]
            {
                0x00
            },
            NSNumber.INTEGER, false, 0, 0.0
        },

        // 1-byte value < sbyte.maxValue
        new object[]
        {
            new byte[]
            {
                0x10
            },
            NSNumber.INTEGER, true, 16, 16.0
        },

        // 1-byte value > sbyte.MaxValue
        new object[]
        {
            new byte[]
            {
                0xFF
            },
            NSNumber.INTEGER, true, byte.MaxValue, (double)byte.MaxValue
        },

        // 2-byte value < short.maxValue
        new object[]
        {
            new byte[]
            {
                0x10, 0x00
            },
            NSNumber.INTEGER, true, 4096, 4096.0
        },

        // 2-byte value > short.maxValue
        new object[]
        {
            new byte[]
            {
                0xFF, 0xFF
            },
            NSNumber.INTEGER, true, ushort.MaxValue, (double)ushort.MaxValue
        },

        // 4-byte value < int.maxValue
        new object[]
        {
            new byte[]
            {
                0x10, 0x00, 0x00, 0x00
            },
            NSNumber.INTEGER, true, 0x10000000, 1.0 * 0x10000000
        },

        // 4-bit value > int.MaxValue
        new object[]
        {
            new byte[]
            {
                0xFF, 0xFF, 0xFF, 0xFF
            },
            NSNumber.INTEGER, true, uint.MaxValue, (double)uint.MaxValue
        },

        // 64-bit value < long.MaxValue
        new object[]
        {
            new byte[]
            {
                0x10, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
            },
            NSNumber.INTEGER, true, 0x1000000000000000, 1.0 * 0x1000000000000000
        },

        // 64-bit value > long.MaxValue
        new object[]
        {
            new byte[]
            {
                0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF
            },
            NSNumber.INTEGER, true, -1, -1.0
        },

        // 128-bit positive value
        new object[]
        {
            new byte[]
            {
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xa0, 0x00
            },
            NSNumber.INTEGER, true, unchecked((long)0xffffffffffffa000), 1.0 * unchecked((long)0xffffffffffffa000)
        },

        // 128-bit negative value
        new object[]
        {
            new byte[]
            {
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff
            },
            NSNumber.INTEGER, true, -1, -1.0
        },

        // REAL values
        // 4-byte value (float)
        new object[]
        {
            "\0\0\0\0"u8.ToArray(),
            NSNumber.REAL, false, 0, 0.0
        },
        new object[]
        {
            "A \0\0"u8.ToArray(),
            NSNumber.REAL, true, 10, 10.0
        },
        new object[]
        {
            new byte[]
            {
                0x3d, 0xcc, 0xcc, 0xcd
            },
            NSNumber.REAL, true, 0, 0.1
        },

        // 8-byte value (double)
        new object[]
        {
            "\0\0\0\0\0\0\0\0"u8.ToArray(),
            NSNumber.REAL, false, 0, 0.0
        },
        new object[]
        {
            "@$\0\0\0\0\0\0"u8.ToArray(),
            NSNumber.REAL, true, 10, 10.0
        },
        new object[]
        {
            new byte[]
            {
                0x3f, 0xb9, 0x99, 0x99, 0x99, 0x99, 0x99, 0x9a
            },
            NSNumber.REAL, true, 0, 0.1
        }
    };

    [Theory]
    [MemberData(nameof(SpanConstructorTestData))]
    public void SpanConstructorTest(byte[] data, int type, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber((Span<byte>)data, type);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    [Fact]
    public void SpanConstructorInvalidValuesTest()
    {
        Assert.Throws<ArgumentNullException>(() => new NSNumber((Span<byte>)null, NSNumber.INTEGER));
        Assert.Throws<ArgumentNullException>(() => new NSNumber((Span<byte>)null, NSNumber.REAL));

        Assert.Throws<ArgumentOutOfRangeException>(() => new NSNumber((Span<byte>)Array.Empty<byte>(),
                                                                      NSNumber.INTEGER));

        Assert.Throws<ArgumentException>(() => new NSNumber((Span<byte>)Array.Empty<byte>(), NSNumber.REAL));
        Assert.Throws<ArgumentException>(() => new NSNumber((Span<byte>)Array.Empty<byte>(), 9));
    }

    [Fact]
    public void StringAndTypeConstructorInvalidValuesTest()
    {
        Assert.Throws<ArgumentNullException>(() => new NSNumber((string)null, NSNumber.INTEGER));
        Assert.Throws<ArgumentNullException>(() => new NSNumber((string)null, NSNumber.REAL));
        Assert.Throws<ArgumentException>(() => new NSNumber("0",              9));
    }

    [Fact]
    public static void NSNumberConstructorTest()
    {
        var number = new NSNumber("10032936613", NSNumber.INTEGER);
        Assert.Equal(NSNumber.INTEGER, number.GetNSNumberType());
        Assert.Equal(10032936613,      number.ToObject());
    }

    [Fact]
    public static void NSNumberWithDecimalTest()
    {
        var number = new NSNumber("1360155352.748765", NSNumber.REAL);
        Assert.Equal("1360155352.748765", number.ToString());
    }

    // The tests below make sure the numbers are being parsed correctly, and do not depend on the culture info
    // being set. Especially, decimal point may vary between cultures and we don't want to take a dependency on that
    // The value being used comes seen in a real property list:
    // <key>TimeZoneOffsetFromUTC</key>
    // <real>7200.000000</real>
    [Fact]
    [UseCulture("en-US")]
    public static void ParseNumberEnTest()
    {
        var number = new NSNumber("7200.000001");
        Assert.True(number.isReal());
        Assert.Equal(7200.000001d, number.ToDouble());
    }

    [Fact]
    [UseCulture("nl-BE")]
    public static void ParseNumberNlTest()
    {
        // As seen in a real property list:
        // <key>TimeZoneOffsetFromUTC</key>
        // <real>7200.000000</real>
        var number = new NSNumber("7200.000001");
        Assert.True(number.isReal());
        Assert.Equal(7200.000001d, number.ToDouble());
    }

    [Fact]
    [UseCulture("en-US")]
    public static void ParseNumberEnTest2()
    {
        // As seen in a real property list:
        // <key>TimeZoneOffsetFromUTC</key>
        // <real>7200.000000</real>
        var number = new NSNumber("7200.000000", NSNumber.REAL);
        Assert.True(number.isReal());
        Assert.Equal(7200d, number.ToDouble());
    }

    [Fact]
    [UseCulture("nl-BE")]
    public static void ParseNumberNlTest2()
    {
        // As seen in a real property list:
        // <key>TimeZoneOffsetFromUTC</key>
        // <real>7200.000000</real>
        var number = new NSNumber("7200.000000", NSNumber.REAL);
        Assert.True(number.isReal());
        Assert.Equal(7200d, number.ToDouble());
    }

    public static IEnumerable<object[]> StringConstructorTestData() => new List<object[]>
    {
        // Long values, formatted as hexadecimal values
        new object[]
        {
            "0x00", false, 0, 0.0
        },
        new object[]
        {
            "0x1000", true, 0x1000, 1.0 * 0x1000
        },
        new object[]
        {
            "0x00001000", true, 0x1000, 1.0 * 0x1000
        },
        new object[]
        {
            "0x0000000000001000", true, 0x1000, 1.0 * 0x1000
        },

        // Long values, formatted as decimal values
        new object[]
        {
            "0", false, 0, 0.0
        },
        new object[]
        {
            "10", true, 10, 10.0
        },

        // Decimal values
        new object[]
        {
            "0.0", false, 0, 0.0
        },
        new object[]
        {
            "0.10", true, 0, 0.1
        },
        new object[]
        {
            "3.14", true, 3, 3.14
        },

        // Boolean values
        new object[]
        {
            "yes", true, 1, 1
        },
        new object[]
        {
            "true", true, 1, 1
        },
        new object[]
        {
            "Yes", true, 1, 1
        },
        new object[]
        {
            "True", true, 1, 1
        },
        new object[]
        {
            "YES", true, 1, 1
        },
        new object[]
        {
            "TRUE", true, 1, 1
        },
        new object[]
        {
            "no", false, 0, 0
        },
        new object[]
        {
            "false", false, 0, 0
        },
        new object[]
        {
            "No", false, 0, 0
        },
        new object[]
        {
            "False", false, 0, 0
        },
        new object[]
        {
            "NO", false, 0, 0
        },
        new object[]
        {
            "FALSE", false, 0, 0
        }
    };

    [Theory]
    [MemberData(nameof(StringConstructorTestData))]
    public void StringConstructorTest(string value, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber(value);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    [Fact]
    public void StringConstructorInvalidValuesTest()
    {
        Assert.Throws<ArgumentException>(() => new NSNumber(null));
        Assert.Throws<ArgumentException>(() => new NSNumber("plist"));
    }

    public static IEnumerable<object[]> Int32ConstructorTestData() => new List<object[]>
    {
        // Long values, formatted as hexadecimal values
        new object[]
        {
            0, false, 0, 0.0
        },
        new object[]
        {
            1, true, 1, 1.0
        },
        new object[]
        {
            -1, true, -1, -1.0
        },
        new object[]
        {
            int.MaxValue, true, int.MaxValue, int.MaxValue
        },
        new object[]
        {
            int.MinValue, true, int.MinValue, int.MinValue
        }
    };

    [Theory]
    [MemberData(nameof(Int32ConstructorTestData))]
    public void Int32ConstructorTest(int value, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber(value);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    public static IEnumerable<object[]> Int64ConstructorTestData() => new List<object[]>
    {
        // Long values, formatted as hexadecimal values
        new object[]
        {
            0, false, 0, 0.0
        },
        new object[]
        {
            1, true, 1, 1.0
        },
        new object[]
        {
            -1, true, -1, -1.0
        },
        new object[]
        {
            long.MaxValue, true, long.MaxValue, long.MaxValue
        },
        new object[]
        {
            long.MinValue, true, long.MinValue, long.MinValue
        }
    };

    [Theory]
    [MemberData(nameof(Int64ConstructorTestData))]
    public void Int64ConstructorTest(long value, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber(value);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    public static IEnumerable<object[]> DoubleConstructorTestData() => new List<object[]>
    {
        // Long values, formatted as hexadecimal values
        new object[]
        {
            0.0, false, 0, 0.0
        },
        new object[]
        {
            1.0, true, 1, 1.0
        },
        new object[]
        {
            -1.0, true, -1, -1.0
        },
        new object[]
        {
            double.Epsilon, true, 0, double.Epsilon
        },
        new object[]
        {
            double.MaxValue, true, long.MaxValue /* Saturates like Java */, double.MaxValue
        },
        new object[]
        {
            double.MinValue, true, long.MinValue, double.MinValue
        }
    };

    [Theory]
    [MemberData(nameof(DoubleConstructorTestData))]
    public void DoubleConstructorTest(double value, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber(value);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    public static IEnumerable<object[]> BoolConstructorTestData() => new List<object[]>
    {
        // Long values, formatted as hexadecimal values
        new object[]
        {
            false, false, 0, 0.0
        },
        new object[]
        {
            true, true, 1, 1.0
        }
    };

    [Theory]
    [MemberData(nameof(BoolConstructorTestData))]
    public void BoolConstructorTest(bool value, bool boolValue, long longValue, double doubleValue)
    {
        var number = new NSNumber(value);
        Assert.Equal(boolValue,   number.ToBool());
        Assert.Equal(longValue,   number.ToLong());
        Assert.Equal(doubleValue, number.ToDouble(), 5);
    }

    [Fact]
    public void EqualTest()
    {
        var a = new NSNumber(2);
        var b = new NSNumber(2);

        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a.Equals(b));
        Assert.True(b.Equals(a));
    }

    [Theory]
    [InlineData("YES")]
    [InlineData("yes")]
    [InlineData("TRUE")]
    [InlineData("true")]
    [UseCulture("tr-TR")]
    public void StringConstructor_ParsesTrueIndependentlyOfCulture(string text)
    {
        var number = new NSNumber(text);

        Assert.True(number.isBoolean());
        Assert.True(number.ToBool());
    }

    [Fact]
    public void XmlIntegerCanBeHexadecimal()
    {
        var array = (NSArray)XmlPropertyListParser.ParseString("<plist><array><integer>0x1F</integer></array></plist>");

        Assert.Equal(new NSNumber(31), array[0]);
    }

    public static IEnumerable<object[]> SpecialRealValues() =>
    [
        ["nan", double.NaN], ["+infinity", double.PositiveInfinity], ["-infinity", double.NegativeInfinity]
    ];

    [Theory]
    [MemberData(nameof(SpecialRealValues))]
    public void SpecialRealValuesAreParsedAndWrittenLikeApple(string symbol, double value)
    {
        Assert.Equal(value, new NSNumber(symbol).ToDouble());
        Assert.Equal(value, new NSNumber(symbol.ToUpperInvariant()).ToDouble());
        Assert.Equal(value, new NSNumber(symbol, NSNumber.REAL).ToDouble());
        Assert.Equal(value, new NSNumber((float)value).ToDouble());

        var number = new NSNumber(value);
        Assert.Equal(value, number.floatValue());
        Assert.Equal(symbol, number.ToString());
        Assert.Contains($"<real>{symbol}</real>", number.ToXmlPropertyList());
        Assert.Throws<InvalidOperationException>(() => number.ToLong());
        Assert.Throws<InvalidOperationException>(() => number.ToInt());

        var dict = new NSDictionary
        {
            { "value", number }
        };

        var parsed = (NSDictionary)BinaryPropertyListParser.Parse(BinaryPropertyListWriter.WriteToArray(dict));
        Assert.Equal(value, ((NSNumber)parsed["value"]).ToDouble());

        parsed = (NSDictionary)XmlPropertyListParser.ParseString(dict.ToXmlPropertyList());
        Assert.Equal(value, ((NSNumber)parsed["value"]).ToDouble());
    }

    [Fact]
    public void NaNIsFalse()
    {
        Assert.False(new NSNumber(double.NaN).ToBool());
        Assert.True(new NSNumber(0.5).ToBool());
        Assert.False(new NSNumber(0.0).ToBool());
    }

    [Fact]
    public void CanParseInfinityWrittenByApple()
    {
        foreach(string file in new[] { "test-files/infinity-xml.plist", "test-files/infinity-binary.plist" })
        {
            var dict = (NSDictionary)PropertyListParser.Parse(new FileInfo(file));
            Assert.Equal(double.PositiveInfinity, ((NSNumber)dict["a"]).ToDouble());
            Assert.Equal(double.NegativeInfinity, ((NSNumber)dict["b"]).ToDouble());
        }
    }

    static NSNumber BinaryRoundTrip(NSNumber number) =>
        (NSNumber)((NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWriter.WriteToArray(new NSArray(number))))[0];

    /// <summary>Like -[NSNumber longValue], real numbers are truncated towards zero, however they are created.</summary>
    [Theory]
    [InlineData(1.5,  1)]
    [InlineData(2.7,  2)]
    [InlineData(-1.5, -1)]
    [InlineData(-2.7, -2)]
    [InlineData(0.4,  0)]
    public void ToLong_TruncatesRealNumbers(double value, long expected)
    {
        Assert.Equal(expected, new NSNumber(value).ToLong());
        Assert.Equal(expected, new NSNumber(value.ToString(CultureInfo.InvariantCulture)).ToLong());
        Assert.Equal(expected, new NSNumber(value.ToString(CultureInfo.InvariantCulture), NSNumber.REAL).ToLong());
        Assert.Equal(expected, BinaryRoundTrip(new NSNumber(value)).ToLong());
        Assert.Equal((int)expected, BinaryRoundTrip(new NSNumber(value)).ToInt());
    }

    [Fact]
    public void Equals_RealNumbersAreEqualRegardlessOfOrigin()
    {
        var      number = new NSNumber(1.5);
        NSNumber parsed = BinaryRoundTrip(number);

        Assert.Equal(number,               parsed);
        Assert.Equal(number.GetHashCode(), parsed.GetHashCode());
        Assert.Equal(number,               new NSNumber("1.5"));
    }

    [Fact]
    public void Equals_ComparesRealNumbersLikeDouble()
    {
        Assert.Equal(new NSNumber(double.NaN),               new NSNumber(double.NaN));
        Assert.Equal(new NSNumber(double.NaN).GetHashCode(), new NSNumber(double.NaN).GetHashCode());
        Assert.NotEqual(new NSNumber(0.0), new NSNumber(-0.0));
    }

    [Fact]
    public void Equals_NumbersOfDifferentTypesAreNotEqual()
    {
        Assert.NotEqual(new NSNumber(1),   new NSNumber(1.0));
        Assert.NotEqual(new NSNumber(1),   new NSNumber(true));
        Assert.NotEqual(new NSNumber(1.0), new NSNumber(true));
        Assert.Equal(new NSNumber(1), new NSNumber(1L));
    }

    /// <summary>Only equal numbers compare as equal, so that ordered sets keep distinct ones.</summary>
    [Fact]
    public void CompareTo_DistinctNumbersWithEqualDoubleValues_AreNotEqual()
    {
        var big    = new NSNumber(1L << 53);
        var bigger = new NSNumber((1L << 53) + 1);

        AssertOrdered(big,              bigger);
        AssertOrdered(new NSNumber(1),   new NSNumber(1.0));
        AssertOrdered(new NSNumber(1.0), new NSNumber(true));
        Assert.Equal(0, new NSNumber(1).CompareTo(new NSNumber(1L)));
        Assert.Equal(2, new NSSet(true, big, bigger).Count);
    }

    [Fact]
    public void CompareTo_RealNumbers_ComparesLikeDouble()
    {
        AssertOrdered(new NSNumber(1.5),  new NSNumber(2.5));
        AssertOrdered(new NSNumber(-0.0), new NSNumber(0.0));
        Assert.Equal(0, new NSNumber(double.NaN).CompareTo(new NSNumber(double.NaN)));
        AssertOrdered(new NSNumber(double.PositiveInfinity), new NSNumber(double.NaN));
        AssertOrdered(new NSNumber(long.MaxValue),           new NSNumber(double.NaN));
    }

    [Fact]
    public void CompareTo_NumbersOfDifferentTypesWithDifferentValues_OrdersByValue()
    {
        AssertOrdered(new NSNumber(1),     new NSNumber(2.5));
        AssertOrdered(new NSNumber(2.5),   new NSNumber(3));
        AssertOrdered(new NSNumber(true),  new NSNumber(2));
        AssertOrdered(new NSNumber(false), new NSNumber(0.5));
    }

    [Fact]
    public void CompareTo_NumbersOfDifferentTypesWithEqualDoubleValues_OrdersByType()
    {
        AssertOrdered(new NSNumber(1), new NSNumber(true));

        // The integer is compared as the double value 2^53 that it rounds to, so it is not greater
        AssertOrdered(new NSNumber((1L << 53) + 1), new NSNumber((double)(1L << 53)));
    }

    static void AssertOrdered(NSNumber smaller, NSNumber greater)
    {
        Assert.True(smaller.CompareTo(greater) < 0);
        Assert.True(greater.CompareTo(smaller) > 0);
    }

    [Fact]
    public void ToString_WritesBooleansInLowerCase()
    {
        Assert.Equal("true",  new NSNumber(true).ToString());
        Assert.Equal("false", new NSNumber(false).ToString());
    }

    [Fact]
    public void Parse_DecodesNumberExtremesIdenticallyFromXmlAndBinary()
    {
        var xml    = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/testNegative-xml.plist"));
        var binary = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/testNegative-bin.plist"));

        Assert.Equal(-1234L,               ((NSNumber)xml["number"]).ToLong());
        Assert.Equal(long.MaxValue,        ((NSNumber)xml["number2"]).ToLong());
        Assert.Equal(-3.12312423423,       ((NSNumber)xml["number3"]).ToDouble());
        Assert.Equal(long.MinValue,        ((NSNumber)xml["number4"]).ToLong());
        Assert.Equal(2.352535353543534e+19, ((NSNumber)xml["number5"]).ToDouble());
        Assert.Equal(-999992312312312.2,   ((NSNumber)xml["number6"]).ToDouble());
        Assert.True(xml.Equals(binary));
    }

    /// <summary>A hexadecimal integer can contain the digit e, which otherwise marks a real number.</summary>
    [Fact]
    public void Init_TextDecidesBetweenIntegerAndReal()
    {
        Assert.Equal(new NSNumber(5),                     new NSNumber("5"));
        Assert.Equal(new NSNumber(-5),                    new NSNumber("-5"));
        Assert.Equal(new NSNumber(0x1E),                  new NSNumber("0x1E"));
        Assert.Equal(new NSNumber(0xe1),                  new NSNumber("0xe1"));
        Assert.Equal(new NSNumber(5.0),                   new NSNumber("5.0"));
        Assert.Equal(new NSNumber(1000.0),                new NSNumber("1e3"));
        Assert.Equal(new NSNumber(1000.0),                new NSNumber("1E3"));
        Assert.Equal(new NSNumber(9.223372036854775808E18), new NSNumber("9223372036854775808"));
        Assert.Throws<ArgumentException>(() => new NSNumber("1.5.2"));
        Assert.Throws<ArgumentException>(() => new NSNumber("e"));
    }
}
