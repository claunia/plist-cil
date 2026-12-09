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
using System.Text;
using System.Text.RegularExpressions;

namespace Claunia.PropertyList;

/// <summary>
///     <para>
///         Parser for ASCII property lists. Supports Apple OS X/iOS and GnuStep/NeXTSTEP format. This parser is based on
///         the recursive descent paradigm, but the underlying grammar is not explicitly defined.
///     </para>
///     <para>Resources on ASCII property list format:</para>
///     <para>https://developer.apple.com/library/mac/#documentation/Cocoa/Conceptual/PropertyLists/OldStylePlists/OldStylePLists.html</para>
///     <para>Property List Programming Guide - Old-Style ASCII Property Lists</para>
///     <para>http://www.gnustep.org/resources/documentation/Developer/Base/Reference/NSPropertyList.html</para>
///     <para>GnuStep - NSPropertyListSerialization class documentation</para>
/// </summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public class ASCIIPropertyListParser
{
    /// <summary>A space</summary>
    public const char WHITESPACE_SPACE = ' ';
    /// <summary>A tabulator</summary>
    public const char WHITESPACE_TAB = '\t';
    /// <summary>A newline</summary>
    public const char WHITESPACE_NEWLINE = '\n';
    /// <summary>A carriage return</summary>
    public const char WHITESPACE_CARRIAGE_RETURN = '\r';

    /// <summary>Token of NSArray start</summary>
    public const char ARRAY_BEGIN_TOKEN = '(';
    /// <summary>Token of NSArray end</summary>
    public const char ARRAY_END_TOKEN = ')';
    /// <summary>Token of NSArray item delimiter</summary>
    public const char ARRAY_ITEM_DELIMITER_TOKEN = ',';

    /// <summary>Token of NSDictionary start</summary>
    public const char DICTIONARY_BEGIN_TOKEN = '{';
    /// <summary>Token of NSDictionary end</summary>
    public const char DICTIONARY_END_TOKEN = '}';
    /// <summary>Token of NSDictionary assignment</summary>
    public const char DICTIONARY_ASSIGN_TOKEN = '=';
    /// <summary>Token of NSDictionary item delimiter</summary>
    public const char DICTIONARY_ITEM_DELIMITER_TOKEN = ';';

    /// <summary>Token of quoted NSString start</summary>
    public const char QUOTEDSTRING_BEGIN_TOKEN = '"';
    /// <summary>Token of quoted NSString end</summary>
    public const char QUOTEDSTRING_END_TOKEN = '"';
    /// <summary>Token of quoted NSString escaped character</summary>
    public const char QUOTEDSTRING_ESCAPE_TOKEN = '\\';

    /// <summary>Token of NSData start</summary>
    public const char DATA_BEGIN_TOKEN = '<';
    /// <summary>Token of NSData end</summary>
    public const char DATA_END_TOKEN = '>';

    /// <summary>Token of GSObject start</summary>
    public const char DATA_BASE64_BEGIN_TOKEN = '[';
    public const char DATA_BASE64_END_TOKEN   = ']';

    public const char DATA_GSOBJECT_BEGIN_TOKEN = '*';
    /// <summary>Token of GSDate start</summary>
    public const char DATA_GSDATE_BEGIN_TOKEN = 'D';
    /// <summary>Token of GSBoolean start</summary>
    public const char DATA_GSBOOL_BEGIN_TOKEN = 'B';
    /// <summary>Token for GSBoolen's <c>true</c></summary>
    public const char DATA_GSBOOL_TRUE_TOKEN = 'Y';
    /// <summary>Token for GSBoolen's <c>false</c></summary>
    public const char DATA_GSBOOL_FALSE_TOKEN = 'N';
    /// <summary>Token for GSInteger</summary>
    public const char DATA_GSINT_BEGIN_TOKEN = 'I';
    /// <summary>Token for GSReal</summary>
    public const char DATA_GSREAL_BEGIN_TOKEN = 'R';

    /// <summary>Token for NSDate date field delimited</summary>
    public const char DATE_DATE_FIELD_DELIMITER = '-';
    /// <summary>Token for NSDate time field delimiter</summary>
    public const char DATE_TIME_FIELD_DELIMITER = ':';
    /// <summary>Token for GSDate date and time delimiter</summary>
    public const char DATE_GS_DATE_TIME_DELIMITER = ' ';
    /// <summary>Token for NSDate date and time delimiter</summary>
    public const char DATE_APPLE_DATE_TIME_DELIMITER = 'T';
    /// <summary>Token for NSDate end</summary>
    public const char DATE_APPLE_END_TOKEN = 'Z';

    /// <summary>Token for comment start</summary>
    public const char COMMENT_BEGIN_TOKEN = '/';
    /// <summary>Second token for multiline comment</summary>
    public const char MULTILINE_COMMENT_SECOND_TOKEN = '*';
    /// <summary>Second token for singleline comment</summary>
    public const char SINGLELINE_COMMENT_SECOND_TOKEN = '/';
    /// <summary>End token for multiline comment</summary>
    public const char MULTILINE_COMMENT_END_TOKEN = '/';

    /**
    * Property list source data
    */
    readonly char[] data;
    /**
    * Current parsing index
    */
    int index;

    /// <summary>The number of the current line, beginning at 1.</summary>
    int lineNo = 1;

    /// <summary>The index of the line break before the current line, -1 for the first line.</summary>
    int lineBeginning = -1;

    /**
    * Only allow subclasses to change instantiation.
    */
    protected ASCIIPropertyListParser() {}

    /// <summary>Creates a new parser for the given property list content.</summary>
    /// <param name="propertyListContent">The content of the property list that is to be parsed.</param>
    ASCIIPropertyListParser(char[] propertyListContent) => data = propertyListContent;

    /// <summary>Parses an ASCII property list file.</summary>
    /// <param name="f">The ASCII property list file..</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    /// <exception cref="IOException">When an error occured while reading from the input stream.</exception>
    public static NSObject Parse(FileInfo f)
    {
        using FileStream fs = f.OpenRead();

        return Parse(fs);
    }

    /// <summary>Parses an ASCII property list from an input stream.</summary>
    /// <param name="fs">The input stream that points to the property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    /// <exception cref="IOException"></exception>
    public static NSObject Parse(Stream fs)
    {
        byte[] buf = PropertyListParser.ReadAll(fs);

        // Don't close the stream - that would be the responsibility of code that class
        // Parse
        return Parse(buf);
    }

    /// <summary>Parses an ASCII property list from a byte array.</summary>
    /// <param name="bytes">The ASCII property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(byte[] bytes) => Parse(bytes.AsSpan());

    /// <summary>Parses an ASCII property list from a byte array.</summary>
    /// <param name="bytes">The ASCII property list data.</param>
    /// <param name="count">The offset at which to start reading the property list.</param>
    /// <param name="offset">The length of the property list.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(byte[] bytes, int offset, int count) => Parse(bytes.AsSpan(offset, count));

    /// <summary>
    ///     Parses an ASCII property list from a byte span. The text encoding is detected from the byte order mark;
    ///     without one, UTF-16 and UTF-32 are detected from the null bytes of the first character, and UTF-8 is assumed
    ///     otherwise.
    /// </summary>
    /// <param name="bytes">The ASCII property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(ReadOnlySpan<byte> bytes) =>
        Parse(bytes, PropertyListParser.DetectEncoding(bytes, out _) ?? Encoding.UTF8);

    /// <summary>Parses an ASCII property list from a byte span that is encoded in the given text encoding.</summary>
    /// <param name="bytes">The ASCII property list data.</param>
    /// <param name="encoding">The text encoding of the property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        if(encoding == null) throw new ArgumentNullException(nameof(encoding));

#if NATIVE_SPAN
        return ParseString(encoding.GetString(bytes));
#else
        return ParseString(encoding.GetString(bytes.ToArray()));
#endif
    }

    /// <summary>Parses an ASCII property list from a text reader. The reader is read to its end, but not closed.</summary>
    /// <param name="reader">The reader that provides the property list's text.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(TextReader reader)
    {
        if(reader == null) throw new ArgumentNullException(nameof(reader));

        return ParseString(reader.ReadToEnd());
    }

    /// <summary>Parses an ASCII property list from a byte array that is encoded in the given text encoding.</summary>
    /// <param name="bytes">The ASCII property list data.</param>
    /// <param name="encoding">The text encoding of the property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(byte[] bytes, Encoding encoding) => Parse(bytes.AsSpan(), encoding);

    /// <summary>Parses an ASCII property list from an input stream that is encoded in the given text encoding.</summary>
    /// <param name="fs">The input stream that points to the property list's data.</param>
    /// <param name="encoding">The text encoding of the property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(Stream fs, Encoding encoding) => Parse(PropertyListParser.ReadAll(fs), encoding);

    /// <summary>Parses an ASCII property list file that is encoded in the given text encoding.</summary>
    /// <param name="f">The ASCII property list file.</param>
    /// <param name="encoding">The text encoding of the property list file.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject Parse(FileInfo f, Encoding encoding)
    {
        using FileStream fs = f.OpenRead();

        return Parse(fs, encoding);
    }

    /// <summary>Parses an ASCII property list from a string.</summary>
    /// <param name="value">The ASCII property list data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="FormatException">When an error occurs during parsing.</exception>
    public static NSObject ParseString(string value)
    {
        var parser = new ASCIIPropertyListParser(value.ToCharArray());

        return parser.Parse();
    }

    /// <summary>Checks whether the given sequence of symbols can be accepted.</summary>
    /// <returns>Whether the given tokens occur at the current parsing position.</returns>
    /// <param name="sequence">The sequence of tokens to look for.</param>
    bool AcceptSequence(params char[] sequence)
    {
        if(index + sequence.Length > data.Length) return false;

        for(int i = 0; i < sequence.Length; i++)
            if(data[index + i] != sequence[i]) return false;

        return true;
    }

    /// <summary>
    ///     Checks whether the given symbols can be accepted, that is, if one of the given symbols is found at the current
    ///     parsing position.
    /// </summary>
    /// <param name="acceptableSymbols">The symbols to check.</param>
    /// <returns>Whether one of the symbols can be accepted or not.</returns>
    bool Accept(params char[] acceptableSymbols)
    {
        if(index >= data.Length) return false;

        foreach(char c in acceptableSymbols)
            if(data[index] == c) return true;

        return false;
    }

    /// <summary>
    ///     Checks whether the given symbol can be accepted, that is, if the given symbols is found at the current parsing
    ///     position.
    /// </summary>
    /// <param name="acceptableSymbol">The symbol to check.</param>
    /// <returns>Whether the symbol can be accepted or not.</returns>
    bool Accept(char acceptableSymbol) => index < data.Length && data[index] == acceptableSymbol;

    /// <summary>Expects the input to have one of the given symbols at the current parsing position.</summary>
    /// <param name="expectedSymbols">The expected symbols.</param>
    /// <exception cref="FormatException">If none of the expected symbols could be found.</exception>
    void Expect(params char[] expectedSymbols)
    {
        if(Accept(expectedSymbols)) return;

        string excString = "Expected '" + expectedSymbols[0] + "'";

        for(int i = 1; i < expectedSymbols.Length; i++) excString += " or '" + expectedSymbols[i] + "'";

        excString += index < data.Length ? " but found '" + data[index] + "'" : " but reached end of input";

        throw CreateParseException(excString, index);
    }

    /// <summary>Expects the input to have the given symbol at the current parsing position.</summary>
    /// <param name="expectedSymbol">The expected symbol.</param>
    /// <exception cref="FormatException">If the expected symbol could be found.</exception>
    void Expect(char expectedSymbol)
    {
        if(!Accept(expectedSymbol))
        {
            throw CreateParseException(index < data.Length
                                           ? $"Expected '{expectedSymbol}' but found '{data[index]}'"
                                           : $"Expected '{expectedSymbol}' but reached end of input", index);
        }
    }

    /// <summary>Reads an expected symbol.</summary>
    /// <param name="symbol">The symbol to read.</param>
    /// <exception cref="FormatException">If the expected symbol could not be read.</exception>
    void Read(char symbol)
    {
        Expect(symbol);
        index++;
    }

    /**
 * Skips the current symbol.
 */
    void Skip() => index++;

    /// <summary>Skips several symbols</summary>
    /// <param name="numSymbols">The amount of symbols to skip.</param>
    void Skip(int numSymbols) => index += numSymbols;

    /**
 * Skips all whitespaces and comments from the current parsing position onward.
 */
    void SkipWhitespacesAndComments()
    {
        bool commentSkipped;

        do
        {
            commentSkipped = false;

            //Skip whitespaces
            while(Accept(WHITESPACE_CARRIAGE_RETURN, WHITESPACE_NEWLINE, WHITESPACE_SPACE, WHITESPACE_TAB))
            {
                TrackLineBreak();
                Skip();
            }

            //Skip single line comments "//..."
            if(AcceptSequence(COMMENT_BEGIN_TOKEN, SINGLELINE_COMMENT_SECOND_TOKEN))
            {
                Skip(2);
                ReadInputUntil(WHITESPACE_CARRIAGE_RETURN, WHITESPACE_NEWLINE);
                commentSkipped = true;
            }

            //Skip multi line comments "/* ... */"
            else if(AcceptSequence(COMMENT_BEGIN_TOKEN, MULTILINE_COMMENT_SECOND_TOKEN))
            {
                Skip(2);

                while(index < data.Length)
                {
                    if(AcceptSequence(MULTILINE_COMMENT_SECOND_TOKEN, MULTILINE_COMMENT_END_TOKEN))
                    {
                        Skip(2);

                        break;
                    }

                    TrackLineBreak();
                    Skip();
                }

                commentSkipped = true;
            }
        } while(commentSkipped); //if a comment was skipped more whitespace or another comment can follow, so skip again
    }

    /// <summary>Reads input until one of the given symbols is found.</summary>
    /// <returns>The input until one the given symbols.</returns>
    /// <param name="symbols">The symbols that can occur after the string to read.</param>
    string ReadInputUntil(params char[] symbols)
    {
        var s = new StringBuilder();

        while(index < data.Length && !Accept(symbols))
        {
            s.Append(data[index]);
            Skip();
        }

        return s.ToString();
    }

    /// <summary>Reads input until the given symbol is found.</summary>
    /// <returns>The input until the given symbol.</returns>
    /// <param name="symbol">The symbol that can occur after the string to read.</param>
    string ReadInputUntil(char symbol)
    {
        var s = new StringBuilder();

        while(index < data.Length && !Accept(symbol))
        {
            s.Append(data[index]);
            TrackLineBreak();
            Skip();
        }

        return s.ToString();
    }

    /// <summary>Parses the property list from the beginning and returns the root object of the property list.</summary>
    /// <returns>The root object of the property list. This can either be a NSDictionary or a NSArray.</returns>
    /// <exception cref="FormatException">When an error occured during parsing</exception>
    public NSObject Parse()
    {
        index = 0;

        if(data.Length == 0) throw CreateParseException("The property list is empty.", 0);

        //Skip Unicode byte order mark (BOM)
        if(data[0] == '\uFEFF') Skip();

        SkipWhitespacesAndComments();
        Expect(DICTIONARY_BEGIN_TOKEN, ARRAY_BEGIN_TOKEN, COMMENT_BEGIN_TOKEN);

        try
        {
            return ParseObject(1);
        }
        catch(IndexOutOfRangeException)
        {
            throw CreateParseException("Reached end of input unexpectedly.", index);
        }
    }

    /// <summary>Parses the NSObject found at the current position in the property list data stream.</summary>
    /// <returns>The parsed NSObject.</returns>
    /// <seealso cref="ASCIIPropertyListParser.index" />
    NSObject ParseObject(int depth)
    {
        if(depth > PropertyListParser.MAX_NESTING_DEPTH)
            throw CreateParseException(PropertyListParser.NESTING_DEPTH_EXCEEDED_MESSAGE, index);

        var      location = new ASCIILocationInformation(index, lineNo, index - lineBeginning);
        NSObject result   = ParseObjectContent(depth);

        if(result != null) result.LocationInformation = location;

        return result;
    }

    NSObject ParseObjectContent(int depth)
    {
        switch(data[index])
        {
            case ARRAY_BEGIN_TOKEN:
            {
                return ParseArray(depth);
            }
            case DICTIONARY_BEGIN_TOKEN:
            {
                return ParseDictionary(depth);
            }
            case DATA_BEGIN_TOKEN:
            {
                return ParseData();
            }
            case QUOTEDSTRING_BEGIN_TOKEN:
            {
                string quotedString = ParseQuotedString();

                //apple dates are quoted strings of length 20 and after the 4 year digits a dash is found
                if(quotedString.Length == 20 && quotedString[4] == DATE_DATE_FIELD_DELIMITER)
                {
                    try
                    {
                        return new NSDate(ValuePreprocessor.Preprocess(quotedString, ValuePreprocessor.Type.DATE));
                    }
                    catch(Exception)
                    {
                        //not a date? --> return string
                        return new NSString(ValuePreprocessor.Preprocess(quotedString, ValuePreprocessor.Type.STRING));
                    }
                }

                return new NSString(ValuePreprocessor.Preprocess(quotedString, ValuePreprocessor.Type.STRING));
            }
            default:
            {
                //0-9
                if(data[index] > 0x2F && data[index] < 0x3A) return ParseDateString();

                //non-numerical -> string or boolean
                string parsedString = ParseString();

                return new NSString(ValuePreprocessor.Preprocess(parsedString, ValuePreprocessor.Type.STRING));
            }
        }
    }

    /// <summary>
    ///     Parses an array from the current parsing position. The prerequisite for calling this method is, that an array
    ///     begin token has been read.
    /// </summary>
    /// <returns>The array found at the parsing position.</returns>
    NSArray ParseArray(int depth)
    {
        //Skip begin token
        Skip();
        SkipWhitespacesAndComments();
        List<NSObject> objects = [];

        while(!Accept(ARRAY_END_TOKEN))
        {
            objects.Add(ParseObject(depth + 1));
            SkipWhitespacesAndComments();

            if(Accept(ARRAY_ITEM_DELIMITER_TOKEN))
                Skip();
            else
                break; //must have reached end of array

            SkipWhitespacesAndComments();
        }

        //parse end token
        Read(ARRAY_END_TOKEN);

        return new NSArray(objects.ToArray());
    }

    /// <summary>
    ///     Parses a dictionary from the current parsing position. The prerequisite for calling this method is, that a
    ///     dictionary begin token has been read.
    /// </summary>
    /// <returns>The dictionary found at the parsing position.</returns>
    NSDictionary ParseDictionary(int depth)
    {
        //Skip begin token
        Skip();
        SkipWhitespacesAndComments();
        var dict = new NSDictionary();

        while(!Accept(DICTIONARY_END_TOKEN))
        {
            //Parse key
            string keyString;

            keyString = Accept(QUOTEDSTRING_BEGIN_TOKEN) ? ParseQuotedString() : ParseString();

            SkipWhitespacesAndComments();

            //Parse assign token
            Read(DICTIONARY_ASSIGN_TOKEN);
            SkipWhitespacesAndComments();

            NSObject nso = ParseObject(depth + 1);
            dict.Add(keyString, nso);
            SkipWhitespacesAndComments();
            Read(DICTIONARY_ITEM_DELIMITER_TOKEN);
            SkipWhitespacesAndComments();
        }

        //skip end token
        Skip();

        return dict;
    }

    /// <summary>
    ///     Parses a data object from the current parsing position. This can either be a NSData object or a GnuStep
    ///     NSNumber or NSDate. The prerequisite for calling this method is, that a data begin token has been read.
    /// </summary>
    /// <returns>The data object found at the parsing position.</returns>
    NSObject ParseData()
    {
        int      dataStartIndex = index;
        NSObject obj            = null;

        //Skip begin token
        Skip();

        if(Accept(DATA_GSOBJECT_BEGIN_TOKEN))
        {
            Skip();

            Expect(DATA_GSBOOL_BEGIN_TOKEN, DATA_GSDATE_BEGIN_TOKEN, DATA_GSINT_BEGIN_TOKEN, DATA_GSREAL_BEGIN_TOKEN);

            if(Accept(DATA_GSBOOL_BEGIN_TOKEN))
            {
                //Boolean
                Skip();
                Expect(DATA_GSBOOL_TRUE_TOKEN, DATA_GSBOOL_FALSE_TOKEN);

                if(Accept(DATA_GSBOOL_TRUE_TOKEN))
                    obj = new NSNumber(ValuePreprocessor.Preprocess(true, ValuePreprocessor.Type.BOOL));
                else
                    obj = new NSNumber(ValuePreprocessor.Preprocess(false, ValuePreprocessor.Type.BOOL));

                //Skip the parsed boolean token
                Skip();
            }
            else if(Accept(DATA_GSDATE_BEGIN_TOKEN))
            {
                //Date
                Skip();
                string dateString = ReadInputUntil(DATA_END_TOKEN);
                obj = new NSDate(ValuePreprocessor.Preprocess(dateString, ValuePreprocessor.Type.DATE));
            }
            else if(Accept(DATA_GSINT_BEGIN_TOKEN, DATA_GSREAL_BEGIN_TOKEN))
            {
                //Number, an integer for <*I...> and a real number for <*R...>
                int numberType = Accept(DATA_GSREAL_BEGIN_TOKEN) ? NSNumber.REAL : NSNumber.INTEGER;
                Skip();
                string numberString = ReadInputUntil(DATA_END_TOKEN);

                try
                {
                    obj = new NSNumber(ValuePreprocessor.Preprocess(numberString,
                                                                    ValuePreprocessor.Type.UNDEFINED_NUMBER),
                                       numberType);
                }
                catch(Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
                {
                    throw CreateParseException("The NSNumber object has an invalid format.", dataStartIndex);
                }
            }

            //parse data end token
            Read(DATA_END_TOKEN);
        }
        else if(Accept(DATA_BASE64_BEGIN_TOKEN))
        {
            //GNUstep Base64 data
            Skip();
            string dataString = ReadInputUntil(DATA_BASE64_END_TOKEN);

            try
            {
                obj = new NSData(ValuePreprocessor.Preprocess(dataString, ValuePreprocessor.Type.DATA));
            }
            catch(FormatException)
            {
                throw CreateParseException("The NSData object could not be parsed.", dataStartIndex);
            }

            //skip Base64 end token
            Read(DATA_BASE64_END_TOKEN);

            //parse data end token
            Read(DATA_END_TOKEN);
        }
        else
        {
            string dataString = ReadInputUntil(DATA_END_TOKEN);
            dataString = Regex.Replace(dataString, "\\s+", "");

            int    numBytes = dataString.Length / 2;
            byte[] bytes    = new byte[numBytes];

            for(int i = 0; i < bytes.Length; i++)
            {
                int nibble1 = HexDigitValue(dataString[i * 2]);
                int nibble2 = HexDigitValue(dataString[i * 2 + 1]);

                if(nibble1 < 0 || nibble2 < 0)
                {
                    throw CreateParseException("The NSData object contains non-hexadecimal characters.",
                                               dataStartIndex);
                }

                bytes[i] = (byte)(nibble1 << 4 | nibble2);
            }

            obj = new NSData(ValuePreprocessor.Preprocess(bytes, ValuePreprocessor.Type.DATA));

            //skip end token
            Skip();
        }

        return obj;
    }

    /// <summary>Attempts to parse a plain string as a date if possible.</summary>
    /// <returns>A NSDate if the string represents such an object. Otherwise a NSString is returned.</returns>
    static int HexDigitValue(char c) => c switch
                                        {
                                            >= '0' and <= '9' => c - '0',
                                            >= 'a' and <= 'f' => c - 'a' + 10,
                                            >= 'A' and <= 'F' => c - 'A' + 10,
                                            _                 => -1
                                        };

    NSObject ParseDateString()
    {
        string numericalString = ParseString();

        if(numericalString.Length <= 4 || numericalString[4] != DATE_DATE_FIELD_DELIMITER)
            return new NSString(ValuePreprocessor.Preprocess(numericalString, ValuePreprocessor.Type.STRING));

        try
        {
            return new NSDate(ValuePreprocessor.Preprocess(numericalString, ValuePreprocessor.Type.DATE));
        }
        catch(Exception)
        {
            //An exception occurs if the string is not a date but just a string
        }

        return new NSString(ValuePreprocessor.Preprocess(numericalString, ValuePreprocessor.Type.STRING));
    }

    /// <summary>
    ///     Parses a plain string from the current parsing position. The string is made up of all characters to the next
    ///     whitespace, delimiter token or assignment token.
    /// </summary>
    /// <returns>The string found at the current parsing position.</returns>
    string ParseString() => ReadInputUntil(WHITESPACE_SPACE,
                                           WHITESPACE_TAB,
                                           WHITESPACE_NEWLINE,
                                           WHITESPACE_CARRIAGE_RETURN,
                                           ARRAY_ITEM_DELIMITER_TOKEN,
                                           DICTIONARY_ITEM_DELIMITER_TOKEN,
                                           DICTIONARY_ASSIGN_TOKEN,
                                           ARRAY_END_TOKEN);

    /// <summary>
    ///     Parses a quoted string, unescaping its escape sequences. The current parsing position must be the opening
    ///     quotation mark.
    /// </summary>
    /// <returns>The unescaped string.</returns>
    /// <exception cref="FormatException">When the string is not terminated or contains an invalid escape sequence.</exception>
    string ParseQuotedString()
    {
        //Skip begin token
        Skip();
        var stringBuilder = new StringBuilder();

        while(true)
        {
            if(index >= data.Length) throw CreateParseException("Reached end of input unexpectedly.", index);

            char c = data[index];

            if(c == QUOTEDSTRING_END_TOKEN) break;

            if(c == QUOTEDSTRING_ESCAPE_TOKEN)
                ParseEscapeSequence(stringBuilder);
            else
            {
                stringBuilder.Append(c);
                TrackLineBreak();
                Skip();
            }
        }

        //skip end token
        Skip();

        return stringBuilder.ToString();
    }

    /// <summary>Unescapes the escape sequences in the contents of a quoted string.</summary>
    /// <param name="s">The contents of a quoted string, without the quotation marks.</param>
    /// <returns>The unescaped string.</returns>
    /// <exception cref="FormatException">When the string contains an invalid escape sequence.</exception>
    public static string ParseQuotedString(string s)
    {
        var parser        = new ASCIIPropertyListParser(s.ToCharArray());
        var stringBuilder = new StringBuilder(s.Length);

        while(parser.index < parser.data.Length)
        {
            if(parser.data[parser.index] == QUOTEDSTRING_ESCAPE_TOKEN)
                parser.ParseEscapeSequence(stringBuilder);
            else
            {
                stringBuilder.Append(parser.data[parser.index]);
                parser.Skip();
            }
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    ///     Parses an escape sequence and appends the character that it stands for. The current parsing position must be
    ///     the backslash that begins the escape sequence.
    /// </summary>
    /// <param name="stringBuilder">The string builder to which the unescaped character is appended.</param>
    /// <exception cref="FormatException">When the escape sequence is invalid or incomplete.</exception>
    void ParseEscapeSequence(StringBuilder stringBuilder)
    {
        int startIndex = index;

        //Skip escape token
        Skip();

        char c = ReadEscapeSequenceChar(startIndex);

        switch(c)
        {
            case '\\':
            case '"':
            case '\'':
                stringBuilder.Append(c);

                break;
            case 'b':
                stringBuilder.Append('\b');

                break;
            case 'n':
                stringBuilder.Append('\n');

                break;
            case 'r':
                stringBuilder.Append('\r');

                break;
            case 't':
                stringBuilder.Append('\t');

                break;
            case 'U':
            case 'u':
            {
                //4 digit hex Unicode value
                int value = 0;

                for(int i = 0; i < 4; i++)
                {
                    int digit = HexDigitValue(ReadEscapeSequenceChar(startIndex));

                    if(digit < 0) throw InvalidEscapeSequence(startIndex);

                    value = value << 4 | digit;
                }

                stringBuilder.Append((char)value);

                break;
            }
            case >= '0' and <= '7':
            {
                //3 digit octal value
                int value = c - '0';

                for(int i = 0; i < 2; i++)
                {
                    char digit = ReadEscapeSequenceChar(startIndex);

                    if(digit is < '0' or > '7') throw InvalidEscapeSequence(startIndex);

                    value = value << 3 | digit - '0';
                }

                stringBuilder.Append((char)value);

                break;
            }
            default:
                throw CreateParseException($"The property list contains an invalid escape sequence: \\{c}", startIndex);
        }
    }

    /// <summary>Reads the next character of an escape sequence.</summary>
    /// <param name="startIndex">The index at which the escape sequence starts.</param>
    /// <returns>The character.</returns>
    /// <exception cref="FormatException">When the input ends before the escape sequence is complete.</exception>
    char ReadEscapeSequenceChar(int startIndex)
    {
        if(index >= data.Length)
        {
            throw CreateParseException("The property list contains a string with an incomplete escape sequence: " +
                                       new string(data, startIndex, index - startIndex), startIndex);
        }

        char c = data[index];
        Skip();

        return c;
    }

    FormatException InvalidEscapeSequence(int startIndex) =>
        CreateParseException("The property list contains a string with an invalid escape sequence: " +
                             new string(data, startIndex, index - startIndex), startIndex);

    /// <summary>Creates an exception for an error at the given index, with its line and column.</summary>
    PropertyListParseException CreateParseException(string message, int errorIndex)
    {
        var location = new ASCIILocationInformation(errorIndex, lineNo, errorIndex - lineBeginning);

        return new PropertyListParseException($"{message} ({location.LineNumber}:{location.ColumnNumber})", errorIndex,
                                              location);
    }

    /// <summary>Counts the line break at the current parsing position, if there is one.</summary>
    void TrackLineBreak()
    {
        // \n or \r\n
        if(data[index] == WHITESPACE_NEWLINE)
        {
            lineNo++;
            lineBeginning = index;
        }

        // Single \r
        if(data[index] == WHITESPACE_CARRIAGE_RETURN &&
           !(index + 1 < data.Length && data[index + 1] == WHITESPACE_NEWLINE))
        {
            lineNo++;
            lineBeginning = index;
        }
    }

    internal static bool IsASCIIEncodable(string text)
    {
        foreach(char c in text)
            if(c > 0x7F) return false;

        return true;
    }
}