using System;
using System.IO;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class NSDateTests
{
    [Fact]
    public static void ConstructorTest()
    {
        var actual   = new NSDate("2000-01-01T00:00:00Z");
        var expected = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, actual.Date.ToUniversalTime());
    }

    [Fact]
    public static void MakeDateStringTest()
    {
        var    date     = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        string expected = "2000-01-01T00:00:00Z";
        string actual   = NSDate.MakeDateString(date);

        Assert.Equal(expected, actual);
    }

    static readonly DateTime ReferenceDate = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public static void BinaryDatesKeepTheirExactValue()
    {
        // Written by Python's plistlib
        var dict = (NSDictionary)PropertyListParser.Parse(new FileInfo("test-files/github-issue106.plist"));

        var plus                   = (NSDate)dict["plus"];
        var minus                  = (NSDate)dict["minus"];
        var subMillisecond         = (NSDate)dict["subMillisecond"];
        var negativeSubMillisecond = (NSDate)dict["negativeSubMillisecond"];

        Assert.Equal(ReferenceDate.AddMilliseconds(1001),  plus.Date);
        Assert.Equal(ReferenceDate.AddMilliseconds(-1001), minus.Date);
        Assert.Equal(0.0006,                                subMillisecond.TimeIntervalSinceReferenceDate);
        Assert.Equal(ReferenceDate.AddTicks(6000),          subMillisecond.Date);
        Assert.Equal(-0.0006,                               negativeSubMillisecond.TimeIntervalSinceReferenceDate);
        Assert.Equal(ReferenceDate.AddTicks(-6000),         negativeSubMillisecond.Date);

        var reparsed = (NSDictionary)BinaryPropertyListParser.Parse(BinaryPropertyListWriter.WriteToArray(dict));
        Assert.Equal(dict, reparsed);
        Assert.Equal(0.0006, ((NSDate)reparsed["subMillisecond"]).TimeIntervalSinceReferenceDate);

        foreach(DateTime date in new[] { ReferenceDate.AddMilliseconds(1001), ReferenceDate.AddMilliseconds(-1001) })
        {
            var array   = new NSArray(new NSDate(date));
            var decoded = (NSArray)BinaryPropertyListParser.Parse(BinaryPropertyListWriter.WriteToArray(array));
            Assert.Equal(date, ((NSDate)decoded[0]).Date);
        }
    }

    [Fact]
    public static void TimeIntervalConstructorKeepsTheValue()
    {
        var date = new NSDate(123.456789);

        Assert.Equal(123.456789,                          date.TimeIntervalSinceReferenceDate);
        Assert.Equal(DateTimeKind.Utc,                    date.Date.Kind);
        Assert.Equal(ReferenceDate.AddTicks(1234567890), date.Date);
        Assert.Equal(new NSDate(ReferenceDate.AddTicks(1234567890)), date);
    }

    [Fact]
    public static void LocalTimesAreConvertedToUniversalTime()
    {
        DateTime utc   = new DateTime(2011, 11, 28, 9, 21, 30, DateTimeKind.Utc);
        DateTime local = utc.ToLocalTime();

        Assert.Equal(new NSDate(utc),                                  new NSDate(local));
        Assert.Equal(utc,                                              new NSDate(local).Date);
        Assert.Equal((utc - ReferenceDate).TotalSeconds,               new NSDate(local).TimeIntervalSinceReferenceDate);
        Assert.Equal((utc - ReferenceDate).TotalSeconds, new NSDate("2011-11-28T09:21:30Z").TimeIntervalSinceReferenceDate);
        Assert.Equal(DateTimeKind.Utc,                                 new NSDate("2011-11-28T09:21:30Z").Date.Kind);
    }

    [Fact]
    public static void GnuStepDatesAreWrittenInUniversalTime()
    {
        var array = new NSArray(new NSDate(new DateTime(2011, 11, 28, 9, 21, 30, DateTimeKind.Utc)));

        Assert.Contains("<*D2011-11-28 09:21:30 +0000>", array.ToGnuStepASCIIPropertyList());
        Assert.Equal(array, ASCIIPropertyListParser.ParseString(array.ToGnuStepASCIIPropertyList()));
    }

    [Fact]
    public static void DatesThatDateTimeCannotRepresentThrowWhenConverted()
    {
        var date = new NSDate(double.NaN);

        Assert.Throws<InvalidOperationException>(() => date.Date);
        Assert.Equal(new NSDate(double.NaN), date);
        Assert.True(new NSDate(1.0).CompareTo(date) < 0);
    }
}
