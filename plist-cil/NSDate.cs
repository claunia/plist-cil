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
using System.Globalization;
using System.Text;

namespace Claunia.PropertyList;

/// <summary>Represents a date</summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public class NSDate : NSObject
{
    static readonly DateTime EPOCH = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // The datetime ends with 'Z', which indicates UTC time. To make sure .NET
    // understands the 'Z' character as a timezone, specify the 'K' format string.
    static readonly string sdfDefault = "yyyy-MM-dd'T'HH:mm:ssK";
    static readonly string sdfGnuStep = "yyyy-MM-dd HH:mm:ss zzz";
    static readonly string[] sdfAll =
    [
        sdfDefault, sdfGnuStep
    ];

    static readonly CultureInfo provider = CultureInfo.InvariantCulture;

    /// <summary>Creates a date from its binary representation.</summary>
    /// <param name="bytes">The date bytes</param>
    public NSDate(ReadOnlySpan<byte> bytes) =>

        //dates are 8 byte big-endian double, seconds since the epoch
        TimeIntervalSinceReferenceDate = BinaryPropertyListParser.ParseDouble(bytes);

    /// <summary>
    ///     Parses a date from its textual representation. That representation has the following pattern:
    ///     <code>yyyy-MM-dd'T'HH:mm:ss'Z'</code>
    /// </summary>
    /// <param name="textRepresentation">The textual representation of the date (ISO 8601 format)</param>
    /// <exception cref="FormatException">When the date could not be parsed, i.e. it does not match the expected pattern.</exception>
    public NSDate(string textRepresentation) : this(ParseDateString(textRepresentation)) {}

    /// <summary>
    ///     Creates a NSDate from a .NET DateTime. A DateTime of unspecified kind is taken for a coordinated universal
    ///     time.
    /// </summary>
    /// <param name="d">The date</param>
    public NSDate(DateTime d)
    {
        if(d.Kind == DateTimeKind.Local) d = d.ToUniversalTime();

        TimeIntervalSinceReferenceDate = (double)(d.Ticks - EPOCH.Ticks) / TimeSpan.TicksPerSecond;
    }

    /// <summary>
    ///     Creates a NSDate from the number of seconds since the reference date, 1 January 2001, 00:00:00 UTC, like Core
    ///     Foundation stores dates.
    /// </summary>
    /// <param name="timeIntervalSinceReferenceDate">The number of seconds since the reference date.</param>
    public NSDate(double timeIntervalSinceReferenceDate) =>
        TimeIntervalSinceReferenceDate = timeIntervalSinceReferenceDate;

    internal override NSObject CreateShallowCopy() => new NSDate(TimeIntervalSinceReferenceDate);

    /// <summary>
    ///     Gets the number of seconds since the reference date, 1 January 2001, 00:00:00 UTC. This is how Core
    ///     Foundation and binary property lists store dates, and it is kept exactly.
    /// </summary>
    public double TimeIntervalSinceReferenceDate { get; }

    /// <summary>Gets the date as a coordinated universal time, to the nearest tick.</summary>
    /// <exception cref="InvalidOperationException">When the date cannot be represented as a DateTime.</exception>
    public DateTime Date
    {
        get
        {
            double ticks = Math.Round(TimeIntervalSinceReferenceDate * TimeSpan.TicksPerSecond);

            if(double.IsNaN(ticks)                                     ||
               ticks < DateTime.MinValue.Ticks - EPOCH.Ticks ||
               ticks > DateTime.MaxValue.Ticks - EPOCH.Ticks)
            {
                throw new InvalidOperationException($"The date {TimeIntervalSinceReferenceDate} seconds after 1 January 2001 cannot be represented as a DateTime.");
            }

            return new DateTime(EPOCH.Ticks + (long)ticks, DateTimeKind.Utc);
        }
    }

    /// <summary>Parses the XML date string and creates a .NET DateTime object from it.</summary>
    /// <returns>The parsed Date</returns>
    /// <param name="textRepresentation">The date string as found in the XML property list</param>
    /// <exception cref="FormatException">Given string cannot be parsed</exception>
    static DateTime ParseDateString(string textRepresentation) =>
        DateTime.ParseExact(textRepresentation, sdfAll, provider,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    /// <summary>
    ///     Generates a String representation of a .NET DateTime object. The string is formatted according to the
    ///     specification for XML property list dates.
    /// </summary>
    /// <param name="date">The date which should be represented.</param>
    /// <returns>The string representation of the date.</returns>
    public static string MakeDateString(DateTime date) => date.ToUniversalTime().ToString(sdfDefault, provider);

    /// <summary>
    ///     Generates a String representation of a .NET DateTime object. The string is formatted according to the
    ///     specification for GnuStep ASCII property list dates.
    /// </summary>
    /// <param name="date">The date which should be represented.</param>
    /// <returns>The string representation of the date.</returns>
    static string MakeDateStringGnuStep(DateTime date) =>
        date.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", provider) + " +0000";

    /// <inheritdoc />
    public override bool Equals(object obj) => obj is NSDate date && Equals(date);

    /// <inheritdoc />
    public override int GetHashCode() => CanonicalBits(TimeIntervalSinceReferenceDate).GetHashCode();

    /// <inheritdoc />
    public override int CompareTo(NSObject other) => other is NSDate otherDate
                                                         ? CompareDoubles(TimeIntervalSinceReferenceDate,
                                                                          otherDate.TimeIntervalSinceReferenceDate)
                                                         : CompareTypes(other);

    internal override void ToXml(StringBuilder xml, int level)
    {
        Indent(xml, level);
        xml.Append("<date>");
        xml.Append(MakeDateString(Date));
        xml.Append("</date>");
    }

    internal override void ToBinary(BinaryPropertyListWriter outPlist)
    {
        outPlist.Write(0x33);
        outPlist.WriteDouble(TimeIntervalSinceReferenceDate);
    }

    /// <summary>Generates a string representation of the date.</summary>
    /// <returns>A string representation of the date.</returns>
    public override string ToString() => Date.ToString();

    internal override void ToASCII(StringBuilder ascii, int level)
    {
        Indent(ascii, level);
        ascii.Append("\"");
        ascii.Append(MakeDateString(Date));
        ascii.Append("\"");
    }

    internal override void ToASCIIGnuStep(StringBuilder ascii, int level)
    {
        Indent(ascii, level);
        ascii.Append("<*D");
        ascii.Append(MakeDateStringGnuStep(Date));
        ascii.Append(">");
    }

    /// <summary>
    ///     Determines whether the specified <see cref="Claunia.PropertyList.NSObject" /> is equal to the current
    ///     <see cref="Claunia.PropertyList.NSDate" />. Dates are equal if they have the same time interval since the
    ///     reference date.
    /// </summary>
    /// <param name="obj">
    ///     The <see cref="Claunia.PropertyList.NSObject" /> to compare with the current
    ///     <see cref="Claunia.PropertyList.NSDate" />.
    /// </param>
    /// <returns>
    ///     <c>true</c> if the specified <see cref="Claunia.PropertyList.NSObject" /> is equal to the current
    ///     <see cref="Claunia.PropertyList.NSDate" />; otherwise, <c>false</c>.
    /// </returns>
    public override bool Equals(NSObject obj) =>
        obj is NSDate date &&
        CanonicalBits(TimeIntervalSinceReferenceDate) == CanonicalBits(date.TimeIntervalSinceReferenceDate);

    public static explicit operator DateTime(NSDate value) => value.Date;

    public static explicit operator NSDate(DateTime value) => new(value);
}