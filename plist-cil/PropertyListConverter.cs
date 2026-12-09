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

using System.IO;

namespace Claunia.PropertyList;

/// <summary>Converts property list files from one format into another.</summary>
public static class PropertyListConverter
{
    /// <summary>Converts a given property list file into the OS X and iOS XML format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToXml(FileInfo inFile, FileInfo outFile) =>
        XmlPropertyListWriter.Write(PropertyListParser.Parse(inFile), outFile);

    /// <summary>Converts a given property list file into the OS X and iOS binary format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    public static void ConvertToBinary(FileInfo inFile, FileInfo outFile) =>
        BinaryPropertyListWriter.Write(PropertyListParser.Parse(inFile), outFile);

    /// <summary>Converts a given property list file into the OS X ASCII format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    /// <exception cref="PropertyListFormatException">When the root is neither a dictionary nor an array.</exception>
    public static void ConvertToASCII(FileInfo inFile, FileInfo outFile)
    {
        switch(PropertyListParser.Parse(inFile))
        {
            case NSDictionary dictionary:
                ASCIIPropertyListWriter.Write(dictionary, outFile);

                break;
            case NSArray array:
                ASCIIPropertyListWriter.Write(array, outFile);

                break;
            default:
                throw new PropertyListFormatException("The root of the given input property list " +
                                                      "is neither a Dictionary nor an Array!");
        }
    }

    /// <summary>Converts a given property list file into the GNUstep ASCII format.</summary>
    /// <param name="inFile">The source file.</param>
    /// <param name="outFile">The target file.</param>
    /// <exception cref="PropertyListFormatException">When the root is neither a dictionary nor an array.</exception>
    public static void ConvertToGnuStepASCII(FileInfo inFile, FileInfo outFile)
    {
        switch(PropertyListParser.Parse(inFile))
        {
            case NSDictionary dictionary:
                ASCIIPropertyListWriter.WriteGnuStep(dictionary, outFile);

                break;
            case NSArray array:
                ASCIIPropertyListWriter.WriteGnuStep(array, outFile);

                break;
            default:
                throw new PropertyListFormatException("The root of the given input property list " +
                                                      "is neither a Dictionary nor an Array!");
        }
    }
}

static class PropertyListWriterHelper
{
    /// <summary>
    ///     Creates a file anew, so that no data of a longer file is left at its end, and its directory if it does
    ///     not exist.
    /// </summary>
    internal static FileStream CreateFile(FileInfo file)
    {
        string parent = file.DirectoryName;

        if(!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) Directory.CreateDirectory(parent);

        return file.Open(FileMode.Create, FileAccess.Write);
    }
}
