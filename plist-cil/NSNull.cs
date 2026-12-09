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
using System.Text;

namespace Claunia.PropertyList;

/// <summary>
///     The null object, which stands for a null element of a <see cref="NSArray" /> or <see cref="NSSet" /> where
///     a <see cref="NSObject" /> is required, such as when comparing or writing them. Arrays and sets return null, not
///     this object.
/// </summary>
public sealed class NSNull : NSObject
{
    static readonly NSNull Null = new();

    NSNull() {}

    /// <summary>Returns the null object for null, or the given object otherwise.</summary>
    internal static NSObject WrapNull(NSObject o) => o ?? Null;

    /// <summary>Returns null for the null object, or the given object otherwise.</summary>
    internal static NSObject UnwrapNull(NSObject o) => o == Null ? null : o;

    internal override void ToXml(StringBuilder xml, int level) =>
        throw new InvalidOperationException("A null value cannot be represented in an XML property list.");

    internal override void ToBinary(BinaryPropertyListWriter outPlist) =>

        // The null object is only allowed in property lists v1+
        outPlist.Write(0x00);

    internal override void ToASCII(StringBuilder ascii, int level) =>
        throw new InvalidOperationException("A null value cannot be represented in an ASCII property list.");

    internal override void ToASCIIGnuStep(StringBuilder ascii, int level) =>
        throw new InvalidOperationException("A null value cannot be represented in an ASCII property list.");

    /// <inheritdoc />
    public override bool Equals(NSObject obj) => obj == Null;

    /// <inheritdoc />
    public override bool Equals(object obj) => obj == Null;

    /// <inheritdoc />
    public override int GetHashCode() => 0;

    /// <inheritdoc />
    public override int CompareTo(NSObject other) => other == Null ? 0 : CompareTypes(other);

    /// <inheritdoc />
    public override string ToString() => "null";
}
