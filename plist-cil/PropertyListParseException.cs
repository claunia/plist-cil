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

namespace Claunia.PropertyList;

/// <summary>
///     The exception that is thrown when an ASCII property list cannot be parsed. It tells where in the property list
///     the error is.
/// </summary>
public class PropertyListParseException : FormatException
{
    /// <summary>Creates a new exception.</summary>
    /// <param name="message">A message containing information about the nature of the exception.</param>
    /// <param name="errorOffset">The offset of the error, in characters from the beginning of the property list.</param>
    /// <param name="locationInformation">The location of the error.</param>
    public PropertyListParseException(string message, int errorOffset, LocationInformation locationInformation) :
        base(message)
    {
        ErrorOffset         = errorOffset;
        LocationInformation = locationInformation;
    }

    /// <summary>Gets the offset of the error, in characters from the beginning of the property list.</summary>
    public int ErrorOffset { get; }

    /// <summary>Gets the location of the error.</summary>
    public LocationInformation LocationInformation { get; }
}
