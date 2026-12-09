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
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public static class IssueTest
{
    /// <summary>
    ///     Makes sure that binary data is line-wrapped correctly when being serialized, in a scenario where the binary
    ///     data is not indented (no leading whitespace).
    /// </summary>
    [Fact]
    public static void RoundtripDataTest()
    {
        string   expected = File.ReadAllText(@"test-files/RoundtripBinary.plist");
        NSObject value    = XmlPropertyListParser.Parse(new FileInfo(@"test-files/RoundtripBinary.plist"));
        string   actual   = value.ToXmlPropertyList();

        Assert.Equal(expected, actual, ignoreLineEndingDifferences: true);
    }

    /// <summary>
    ///     Makes sure that binary data is line-wrapped correctly when being serialized, in a scenario where the binary
    ///     data is indented.
    /// </summary>
    [Fact]
    public static void RoundtripDataTest2()
    {
        string   expected = File.ReadAllText(@"test-files/RoundtripBinaryIndentation.plist");
        NSObject value    = XmlPropertyListParser.Parse(new FileInfo(@"test-files/RoundtripBinaryIndentation.plist"));
        string   actual   = value.ToXmlPropertyList();

        Assert.Equal(expected, actual, ignoreLineEndingDifferences: true);
    }

    [Fact]
    public static void RoundtripRealTest()
    {
        string   expected = File.ReadAllText(@"test-files/RoundtripReal.plist");
        NSObject value    = XmlPropertyListParser.Parse(new FileInfo(@"test-files/RoundtripReal.plist"));
        string   actual   = value.ToXmlPropertyList();

        Assert.Equal(expected, actual, false, true);
    }

    [Fact]
    public static void RoundtripTest()
    {
        string   expected = File.ReadAllText(@"test-files/Roundtrip.plist");
        NSObject value    = XmlPropertyListParser.Parse(new FileInfo(@"test-files/Roundtrip.plist"));
        string   actual   = value.ToXmlPropertyList();

        Assert.Equal(expected, actual, false, true);
    }

    [Fact]
    public static void TestIssue16()
    {
        float x = ((NSNumber)PropertyListParser.Parse(new FileInfo("test-files/issue16.plist"))).floatValue();
        Assert.True(x == (float)2.71828);
    }

    [Fact]
    public static void TestIssue18()
    {
        var x = new NSNumber(-999);
        BinaryPropertyListWriter.Write(x, new FileInfo("test-files/out-testIssue18.plist"));
        NSObject y = PropertyListParser.Parse(new FileInfo("test-files/out-testIssue18.plist"));
        Assert.True(x.Equals(y));
    }

    [Fact]
    public static void TestIssue21()
    {
        string x = ((NSString)PropertyListParser.Parse(new FileInfo("test-files/issue21.plist"))).ToString();
        Assert.Equal("Lot&s of &persand&s and other escapable \"\'<>€ characters", x);
    }

    [Fact]
    public static void TestIssue22()
    {
        var x1 = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue22-emoji.plist"));
        var x2 = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue22-emoji-xml.plist"));
        BinaryPropertyListWriter.Write(x1, new FileInfo("test-files/out-testIssue22.plist"));
        var y1 = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/out-testIssue22.plist"));
        XmlPropertyListWriter.Write(x2, new FileInfo("test-files/out-testIssue22-xml.plist"));
        var y2 = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/out-testIssue22-xml.plist"));
        Assert.True(x1.Equals(x2));
        Assert.True(x1.Equals(y1));
        Assert.True(x1.Equals(y2));
        Assert.True(x2.Equals(y1));
        Assert.True(x2.Equals(y2));

        string emojiString = "Test Test, \uD83D\uDE30\u2754\uD83D\uDC4D\uD83D\uDC4E\uD83D\uDD25";

        Assert.Equal(emojiString, x1.ObjectForKey("emojiString").ToString());
        Assert.Equal(emojiString, x2.ObjectForKey("emojiString").ToString());
        Assert.Equal(emojiString, y1.ObjectForKey("emojiString").ToString());
        Assert.Equal(emojiString, y2.ObjectForKey("emojiString").ToString());
    }

    [Fact(Skip = "Support for property lists with a root element which is not plist is not implemented")]
    public static void TestIssue30()
    {
#pragma warning disable 219
        var arr = (NSArray)PropertyListParser.Parse(new FileInfo("test-files/issue30.plist"));
#pragma warning restore 219
    }

    [Fact]
    public static void TestIssue33()
    {
#pragma warning disable 219
        var dict = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue33.pbxproj"));
#pragma warning restore 219
    }

    [Fact]
    public static void TestIssue38()
    {
        var dict = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue33.pbxproj"));

        NSObject fileRef =
            ((NSDictionary)((NSDictionary)dict.Get("objects")).Get("65541A9C16D13B8C00A968D5")).Get("fileRef");

        Assert.True(fileRef.Equals(new NSString("65541A9B16D13B8C00A968D5")));
    }

    [Fact]
    public static void TestIssue4()
    {
        var d = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue4.plist"));
        Assert.Equal("Kid\u2019s iPhone", ((NSString)d.ObjectForKey("Device Name")).ToString());
    }

    [Fact]
    public static void TestIssue49()
    {
        var dict = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/issue49.plist"));
        Assert.Empty(dict);
    }

    [Fact]
    public static void TestIssue7()
    {
        // also a test for issue 12
        // the issue4 test has a UTF-16-BE string in its binary representation
        NSObject x = PropertyListParser.Parse(new FileInfo("test-files/issue4.plist"));
        BinaryPropertyListWriter.Write(x, new FileInfo("test-files/out-testIssue7.plist"));
        NSObject y = PropertyListParser.Parse(new FileInfo("test-files/out-testIssue7.plist"));
        Assert.True(x.Equals(y));
    }

    [Fact]
    public static void TestRealInResourceRule()
    {
        var dict = (NSDictionary)XmlPropertyListParser.Parse(new FileInfo("test-files/ResourceRules.plist"));
        Assert.Single(dict);
        Assert.True(dict.ContainsKey("weight"));

        object weight = dict["weight"].ToObject();
        Assert.IsType<double>(weight);
        Assert.Equal(10d, (double)weight);
    }

    [Fact]
    public static void TestIssue42_CorruptedOffsetTable() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue42.plist")));

    [Fact]
    public static void TestIssue72_HugeNumberOfObjects() =>
        Assert.Throws<PropertyListFormatException>(() =>
                                                       BinaryPropertyListParser.Parse(new FileInfo("test-files/github-issue72.plist")));

    [Fact]
    public static void TestIssue73_BinaryPropertyListHeaderWithTwoByteUnicodeChar() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-2.plist")));

    [Fact]
    public static void TestIssue73_BinaryPropertyListDataTooShort() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-3.plist")));

    [Fact]
    public static void TestIssue73_FileTooShort() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-4.plist")));

    [Fact]
    public static void TestIssue73_InvalidBinaryPropertyListHeader() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-6.plist")));

    public static IEnumerable<object[]> Issue82ErrorFiles() =>
        Directory.GetFiles("test-files/github-issue82").Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(Issue82ErrorFiles))]
    public static void TestIssue82_IndexOutOfBoundsExceptions(string file) =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo(file)));

    [Fact]
    public static void TestIssue78_NullReferenceExceptionForInvalidNSDictionaryKey() =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue78.plist")));

    public static IEnumerable<object[]> Issue75ErrorFiles() =>
        Directory.GetFiles("test-files/github-issue75").Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(Issue75ErrorFiles))]
    public static void TestIssue75_CyclicReferencesInBinaryPropertyLists(string file) =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo(file)));

    [Fact]
    public static void TestIssue67_EmptyAsciiPlist()
    {
        using var stream = new MemoryStream("/* Localized versions of Info.plist keys */"u8.ToArray());

        Assert.Throws<PropertyListParseException>(() => ASCIIPropertyListParser.Parse(stream));
    }

    [Fact]
    public static void TestIssue73_AsciiPropertyListWithNullBytesInComment() =>
        Assert.Throws<PropertyListParseException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-5.plist")));

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{ a")]
    [InlineData("{ a = ")]
    [InlineData("{ a = b")]
    [InlineData("( a,")]
    [InlineData("( \"a")]
    [InlineData("// comment")]
    public static void TestAsciiPropertyListEndingUnexpectedly(string plist) =>
        Assert.Throws<PropertyListParseException>(() => ASCIIPropertyListParser.ParseString(plist));

    [Fact]
    public static void TestIssue73_AsciiPropertyListWithNonHexadecimalData() =>
        Assert.Throws<PropertyListParseException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue73-1.plist")));

    [Fact]
    public static void TestIssue76_UnexpectedArgumentExceptionForInvalidNumberInAsciiPropertyList() =>
        Assert.Throws<PropertyListParseException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue76.plist")));

    public static IEnumerable<object[]> Issue74ErrorFiles() =>
        Directory.GetFiles("test-files/github-issue74").Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(Issue74ErrorFiles))]
    public static void TestIssue74_UnsupportedOperationException(string file) =>
        Assert.Throws<PropertyListFormatException>(() => PropertyListParser.Parse(new FileInfo(file)));

    [Fact]
    public static void TestIssue76_UnexpectedArgumentExceptionForInvalidNumberInXmlPropertyList() =>
        Assert.Throws<PropertyListFormatException>(() =>
                                                       PropertyListParser.Parse(new FileInfo("test-files/github-issue76-xml.plist")));

    [Fact]
    public static void TestIssue88_ProvidesCorrectErrorIndex()
    {
        string fileContents = File.ReadAllText("test-files/github-issue88.plist");

        PropertyListParseException ex =
            Assert.Throws<PropertyListParseException>(() => PropertyListParser.Parse(new FileInfo("test-files/github-issue88.plist")));

        int errorOffset = fileContents.IndexOf('\\');

        Assert.Contains("\\d",                ex.Message);
        Assert.Equal(errorOffset, ex.ErrorOffset);
    }

    [Fact]
    public static void TestIssue41_NullValuesInDictionariesAreIgnored()
    {
        var nullMap = new Dictionary<string, object>
        {
            ["key"] = null
        };

        var nullDict = (NSDictionary)NSObject.Wrap(nullMap);
        Assert.Empty(nullDict);

        nullDict.Add("test", (NSObject)null);
        Assert.Empty(nullDict);

        nullDict.Add("test", (object)null);
        Assert.Empty(nullDict);

        nullDict["test"] = null;
        Assert.Empty(nullDict);

        Assert.Empty((NSDictionary)PropertyListParser.Parse(Encoding.UTF8.GetBytes(nullDict.ToXmlPropertyList())));
    }

    [Fact]
    public static void TestWrapNullReturnsNull() => Assert.Null(NSObject.Wrap((object)null));

    public static IEnumerable<object[]> AllObjectTypes() =>
    [
        [new NSArray()], [new NSData([1])], [new NSDate(DateTime.UtcNow)], [new NSDictionary()],
        [new NSNumber(1)], [new NSSet()], [new NSString("a")], [new UID(1u)]
    ];

    [Theory]
    [MemberData(nameof(AllObjectTypes))]
    public static void TestEqualsNullDoesNotThrow(NSObject obj)
    {
        Assert.False(obj.Equals((object)null));
        Assert.False(obj.Equals((NSObject)null));
    }

    [Fact]
    public static void TestIssue41_NullValuesInArrays()
    {
        string[] strArr = ["", null, null];
        var      nsArr  = (NSArray)NSObject.Wrap(strArr);

#pragma warning disable CS0612 // Type or member is obsolete
        Assert.True(nsArr.ContainsObject(null));
        Assert.Equal(1, nsArr.IndexOfObject(null));
#pragma warning restore CS0612
        Assert.Null(nsArr[1]);
        Assert.Null(nsArr[2]);
        Assert.Equal(new object[] { "", null, null }, (object[])nsArr.ToObject());

        Assert.Throws<InvalidOperationException>(() => nsArr.ToXmlPropertyList());
        Assert.Throws<InvalidOperationException>(() => nsArr.ToASCIIPropertyList());
        Assert.Throws<InvalidOperationException>(() => nsArr.ToGnuStepASCIIPropertyList());

        // The null object requires version 1.0 of the binary format
        Assert.Throws<IOException>(() => BinaryPropertyListWriter.WriteToArray(nsArr));

        Assert.True(nsArr.Equals(new NSArray(new NSString(""), null, null)));
        Assert.False(nsArr.Equals(new NSArray(new NSString(""), null, new NSString(""))));
    }

    [Fact]
    public static void TestNullValuesInSets()
    {
        var set = new NSSet(new NSString("a"), null);

        Assert.Equal(2, set.Count);
        Assert.True(set.ContainsObject(null));
        Assert.Contains(null,                  set.AllObjects());
        Assert.Contains(null,                  set.Cast<NSObject>());
        Assert.Equal(new NSString("a"), set.Member(new NSString("a")));

        set.RemoveObject(null);

        Assert.False(set.ContainsObject(null));
        Assert.Equal(new NSObject[] { new NSString("a") }, set.AllObjects());

        set.AddObject(null);

        Assert.Throws<InvalidOperationException>(() => set.ToXmlPropertyList());
    }

    [Fact]
    public static void TestArraysWithEqualElementsAreEqual()
    {
        var a = new NSArray(new NSString("a"), new NSNumber(1));
        var b = new NSArray(new NSString("a"), new NSNumber(1));

        Assert.True(a.Equals((object)b));
        Assert.True(a.Equals((NSObject)b));
    }

    [Fact]
    public static void TestIssue80_ExceptionForUidAddedToOrderedSet()
    {
        var set = new NSSet(true);
        set.AddObject(new UID(42u));
        set.AddObject(new UID(7u));

        Assert.Equal(new NSObject[] { new UID(7u), new UID(42u) }, set.AllObjects());
    }

    [Fact]
    public static void TestDictionariesWithDifferentKeysCanBeCompared()
    {
        var a = new NSDictionary { { "a", new NSNumber(1) } };
        var b = new NSDictionary { { "b", new NSNumber(1) } };

        Assert.True(a.CompareTo(b) < 0);
        Assert.True(b.CompareTo(a) > 0);
        Assert.Equal(0, a.CompareTo(new NSDictionary { { "a", new NSNumber(1) } }));
    }

    [Fact]
    public static void TestGzipInputStream()
    {
        const string plistFile = "test-files/test-gzipinputstream-issue.plist";

        using var zipped = new MemoryStream();

        using(var gzip = new GZipStream(zipped, CompressionMode.Compress, true))
        {
            byte[] bytes = File.ReadAllBytes(plistFile);
            gzip.Write(bytes, 0, bytes.Length);
        }

        zipped.Position = 0;
        using var unzipped = new GZipStream(zipped, CompressionMode.Decompress);

        NSObject zippedObject = PropertyListParser.Parse(unzipped);
        NSObject normalObject = PropertyListParser.Parse(new FileInfo(plistFile));

        Assert.True(normalObject.Equals(zippedObject));
    }

    [Fact]
    public static void TestIssue31_FalsePositiveForGZipInsideDataElement()
    {
        var dict  = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/github-issue31.plist"));
        var files = (NSDictionary)dict["files2"];
        var hash  = (NSData)((NSDictionary)files["Base.lproj/Main.storyboardc/MainController.nib"])["hash"];

        Assert.Equal("1f8b2ef69414fa70ff578a697cfc0919235c8eff",
                     string.Concat(hash.Bytes.Select(b => b.ToString("x2"))));
    }

    [Fact]
    public static void TestEqualDictionariesAreEqualAsObjects()
    {
        var a = new NSDictionary { { "a", new NSString("b") } };
        var b = new NSDictionary { { "a", new NSString("b") } };

        Assert.True(a.Equals((object)b));
        Assert.True(new NSArray(a).Equals(new NSArray(b)));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals((object)new NSDictionary()));
    }
}
