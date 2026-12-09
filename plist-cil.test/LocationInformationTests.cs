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

using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class LocationInformationTests
{
    [Theory]
    [InlineData("test-files/test1-ascii.plist",                    "valueA", "\"value&\\U0042\"", "<00000004 10410820 82>")]
    [InlineData("test-files/test1-ascii-multiline-handling.plist", "valueA", "\"Multi",           "<00000004")]
    public void Ascii_ProvidesCorrectObjectLocations(string file, string keyA, string keyB, string data)
    {
        string   text  = File.ReadAllText(file);
        string[] lines = Regex.Split(text, "\r\n|\r|\n");

        void Check(NSObject obj, string token)
        {
            var location = Assert.IsType<ASCIILocationInformation>(obj.LocationInformation);
            Assert.Equal(text.IndexOf(token, StringComparison.Ordinal), location.Offset);
            Assert.Equal(lines[location.LineNumber - 1].IndexOf(token, StringComparison.Ordinal),
                         location.ColumnNumber - 1);
        }

        var d = (NSDictionary)PropertyListParser.Parse(new FileInfo(file));
        Check(d,          "{");
        Check(d["keyA"],  keyA);
        Check(d["key&B"], keyB);
        Check(d["date"],  "\"2011-11-28T09:21:30Z\"");
        Check(d["data"],  data);

        var array = (NSArray)d["array"];
        Check(array,    "(");
        Check(array[0], "YES");
        Check(array[1], "NO");
        Check(array[2], "87");
        Check(array[3], "3.14159");
    }

    [Fact]
    public void Ascii_ErrorsTellTheirLocation()
    {
        PropertyListParseException ex =
            Assert.Throws<PropertyListParseException>(() =>
                                                          ASCIIPropertyListParser.ParseString("{\n  a = b;\n  c = (1, \"x\\q\");\n}"));

        var location = Assert.IsType<ASCIILocationInformation>(ex.LocationInformation);
        Assert.Equal(3,  location.LineNumber);
        Assert.Equal(13, location.ColumnNumber); // the backslash of the invalid escape sequence
        Assert.Contains("(3:13)", ex.Message);
    }

    [Fact]
    public void Binary_ProvidesCorrectObjectLocations()
    {
        var d = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/test1-binary.plist"));

        Assert.Equal(0, Assert.IsType<BinaryLocationInformation>(d.LocationInformation).Id);

        // each dictionary key is serialized as an NSObject, as we have 5 keys, the next value object has ID 6
        Assert.Equal(6, ((BinaryLocationInformation)d["keyA"].LocationInformation).Id);
        Assert.Equal(7, ((BinaryLocationInformation)d["key&B"].LocationInformation).Id);
        Assert.Equal(8, ((BinaryLocationInformation)d["date"].LocationInformation).Id);
        Assert.Equal(9, ((BinaryLocationInformation)d["data"].LocationInformation).Id);

        var array = (NSArray)d["array"];
        Assert.Equal(10, ((BinaryLocationInformation)array.LocationInformation).Id);

        for(int i = 0; i < 4; i++)
        {
            var location = (BinaryLocationInformation)array[i].LocationInformation;
            Assert.Equal(11 + i, location.Id);
            Assert.True(location.Offset >= 8);
        }
    }

    [Fact]
    public void Binary_ErrorsTellTheirLocation()
    {
        // An array whose second element has an unknown type
        byte[] plist =
        [
            .. "bplist00"u8.ToArray(), 0xA2, 0x01, 0x02, 0x08, 0x90, 0x08, 0x0B, 0x0C,
            0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 13
        ];

        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() => BinaryPropertyListParser.Parse(plist));

        var location = Assert.IsType<BinaryLocationInformation>(ex.LocationInformation);
        Assert.Equal(2,  location.Id);
        Assert.Equal(12, location.Offset);
    }

    [Fact]
    public void Xml_ProvidesCorrectObjectLocations()
    {
        string[] lines = File.ReadAllLines("test-files/test1.plist");

        void Check(NSObject obj, string xpath, string element)
        {
            var location = Assert.IsType<XmlLocationInformation>(obj.LocationInformation);
            Assert.Equal(xpath, location.XPath);
            Assert.True(location.HasLineInformation);

            // The position is that of the element name
            string line = lines[location.LineNumber - 1];
            Assert.Equal("<" + element, line.Substring(location.ColumnNumber - 2, element.Length + 1));
        }

        var d = (NSDictionary)XmlPropertyListParser.Parse(new FileInfo("test-files/test1.plist"));
        Check(d,          "/plist/dict",      "dict");
        Check(d["keyA"],  "/plist/dict/*[2]", "string");
        Check(d["key&B"], "/plist/dict/*[4]", "string");
        Check(d["date"],  "/plist/dict/*[6]", "date");
        Check(d["data"],  "/plist/dict/*[8]", "data");

        var array = (NSArray)d["array"];
        Check(array,    "/plist/dict/*[10]",      "array");
        Check(array[0], "/plist/dict/*[10]/*[1]", "true");
        Check(array[3], "/plist/dict/*[10]/*[4]", "real");
    }

    [Fact]
    public void Xml_ErrorsTellTheirLocation()
    {
        PropertyListFormatException ex =
            Assert.Throws<PropertyListFormatException>(() =>
                                                           XmlPropertyListParser.ParseString("<plist>\n<array>\n  <integer>x</integer>\n</array>\n</plist>"));

        var location = Assert.IsType<XmlLocationInformation>(ex.LocationInformation);
        Assert.Equal("/plist/array/*[1]", location.XPath);
        Assert.Equal(3,                   location.LineNumber);
        Assert.Equal(4,                   location.ColumnNumber);
    }

    [Fact]
    public void Xml_DocumentWithoutLineInformationProvidesXPath()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<plist><array><string>a</string></array></plist>");

        var array    = (NSArray)XmlPropertyListParser.Parse(doc);
        var location = Assert.IsType<XmlLocationInformation>(array[0].LocationInformation);

        Assert.False(location.HasLineInformation);
        Assert.Equal("/plist/array/*[1]", location.XPath);
        Assert.Equal("XPath: /plist/array/*[1]", location.Description);
    }

    [Fact]
    public void CreatedObjectsHaveNoLocation() => Assert.Null(new NSString("a").LocationInformation);
}
