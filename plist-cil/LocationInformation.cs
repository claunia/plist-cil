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

namespace Claunia.PropertyList;

/// <summary>Information about where a parsed object, or an error, is located in a property list.</summary>
public abstract class LocationInformation
{
    /// <summary>Gets a description of the location.</summary>
    public abstract string Description { get; }

    /// <inheritdoc />
    public override string ToString() => Description;
}

/// <summary>The location of an object in an ASCII property list.</summary>
public sealed class ASCIILocationInformation : LocationInformation
{
    internal ASCIILocationInformation(int offset, int lineNumber, int columnNumber)
    {
        Offset       = offset;
        LineNumber   = lineNumber;
        ColumnNumber = columnNumber;
    }

    /// <summary>Gets the offset of the object, in characters from the beginning of the property list.</summary>
    public int Offset { get; }

    /// <summary>Gets the number of the line of the object, beginning at 1.</summary>
    public int LineNumber { get; }

    /// <summary>Gets the number of the column of the object, beginning at 1.</summary>
    public int ColumnNumber { get; }

    /// <inheritdoc />
    public override string Description => $"Line: {LineNumber}, Column: {ColumnNumber}, Offset: {Offset}";
}

/// <summary>The location of an object in a binary property list.</summary>
public sealed class BinaryLocationInformation : LocationInformation
{
    internal BinaryLocationInformation(int id, int offset)
    {
        Id     = id;
        Offset = offset;
    }

    /// <summary>Gets the ID of the object.</summary>
    public int Id { get; }

    /// <summary>Gets the offset of the object, in bytes from the beginning of the property list.</summary>
    public int Offset { get; }

    /// <inheritdoc />
    public override string Description => $"Object ID: {Id}, Offset: {Offset}";
}

/// <summary>The location of an object in an XML property list.</summary>
public sealed class XmlLocationInformation : LocationInformation
{
    internal XmlLocationInformation(string xPath, int lineNumber, int columnNumber)
    {
        XPath        = xPath;
        LineNumber   = lineNumber;
        ColumnNumber = columnNumber;
    }

    /// <summary>Gets the XPath of the element of the object.</summary>
    public string XPath { get; }

    /// <summary>
    ///     Gets whether the line and column of the element are known. They are not known for a property list that is
    ///     parsed from an <see cref="System.Xml.XmlDocument" />.
    /// </summary>
    public bool HasLineInformation => LineNumber > 0 && ColumnNumber > 0;

    /// <summary>Gets the number of the line of the element, beginning at 1, or -1 if it is not known.</summary>
    public int LineNumber { get; }

    /// <summary>Gets the number of the column of the element, beginning at 1, or -1 if it is not known.</summary>
    public int ColumnNumber { get; }

    /// <inheritdoc />
    public override string Description => HasLineInformation
                                              ? $"Line: {LineNumber}, Column: {ColumnNumber}, XPath: {XPath}"
                                              : $"XPath: {XPath}";
}
