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
using System.IO;
using System.Text;

namespace Claunia.PropertyList;

/// <summary>Writes property lists in the ASCII format of OS X and in the ASCII format of GNUstep.</summary>
public static class ASCIIPropertyListWriter
{
    /// <summary>Writes a property list with the given dictionary as root into an ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file. Its directory is created if it does not exist.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void Write(NSDictionary root, FileInfo outFile) =>
        WriteFile(root?.ToASCIIPropertyList(), outFile, nameof(root));

    /// <summary>Writes a property list with the given array as root into an ASCII file.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file. Its directory is created if it does not exist.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void Write(NSArray root, FileInfo outFile) =>
        WriteFile(root?.ToASCIIPropertyList(), outFile, nameof(root));

    /// <summary>Writes a property list with the given dictionary as root into an ASCII file in the GNUstep format.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file. Its directory is created if it does not exist.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void WriteGnuStep(NSDictionary root, FileInfo outFile) =>
        WriteFile(root?.ToGnuStepASCIIPropertyList(), outFile, nameof(root));

    /// <summary>Writes a property list with the given array as root into an ASCII file in the GNUstep format.</summary>
    /// <param name="root">The root object.</param>
    /// <param name="outFile">The output file. Its directory is created if it does not exist.</param>
    /// <exception cref="IOException">When an error occurs during the writing process.</exception>
    public static void WriteGnuStep(NSArray root, FileInfo outFile) =>
        WriteFile(root?.ToGnuStepASCIIPropertyList(), outFile, nameof(root));

    static void WriteFile(string text, FileInfo outFile, string rootName)
    {
        if(text    == null) throw new ArgumentNullException(rootName);
        if(outFile == null) throw new ArgumentNullException(nameof(outFile));

        using Stream stream = PropertyListWriterHelper.CreateFile(outFile);
        using var    w      = new StreamWriter(stream, Encoding.ASCII);

        w.Write(text);
    }
}
