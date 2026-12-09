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
///     A PropertyListFormatException is thrown by the various property list format parsers when an error in the
///     format of the given property list is encountered.
/// </summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public class PropertyListFormatException : PropertyListException
{
    /// <summary>Creates a new exception with the given message.</summary>
    /// <param name="message">A message containing information about the nature of the exception.</param>
    public PropertyListFormatException(string message) : base(message) {}

    /// <summary>Creates a new exception with the given message and the exception that caused it.</summary>
    /// <param name="message">A message containing information about the nature of the exception.</param>
    /// <param name="inner">The exception that is the cause of this exception.</param>
    public PropertyListFormatException(string message, Exception inner) : base(message, inner) {}

    /// <summary>Creates a new exception with the given message, the location of the error and its cause.</summary>
    /// <param name="message">A message containing information about the nature of the exception.</param>
    /// <param name="locationInformation">The location of the error in the property list.</param>
    /// <param name="inner">The exception that is the cause of this exception, or <c>null</c>.</param>
    public PropertyListFormatException(string message, LocationInformation locationInformation, Exception inner = null)
        : base(message, inner) => LocationInformation = locationInformation;

    /// <summary>Gets the location of the error in the property list, if it is known.</summary>
    public LocationInformation LocationInformation { get; internal set; }

    /// <summary>
    ///     Sets the location of the error if it is not known yet. Meant for exception filters, so it never lets the
    ///     filter catch the exception.
    /// </summary>
    /// <returns>Always <c>false</c>.</returns>
    internal bool SetLocationIfUnknown(LocationInformation locationInformation)
    {
        LocationInformation ??= locationInformation;

        return false;
    }
}