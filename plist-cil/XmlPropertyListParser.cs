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
using System.Linq;
using System.Text;
using System.Xml;

namespace Claunia.PropertyList;

/// <summary>Parses XML property lists.</summary>
/// @author Daniel Dreibrodt
/// @author Natalia Portillo
public static class XmlPropertyListParser
{
    /// <summary>Parses a XML property list file.</summary>
    /// <param name="f">The XML property list file.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(FileInfo f) => Parse(File.ReadAllBytes(f.FullName));

    /// <summary>Parses a XML property list from a byte array.</summary>
    /// <param name="bytes">The byte array containing the property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(byte[] bytes)
    {
        Encoding encoding = PropertyListParser.DetectEncoding(bytes, out int bomLength);

        // The XML reader switches to the encoding that the XML declaration names, but .NET takes "UTF-32" and
        // "UTF-16" for little-endian, whereas Unicode and other platforms take them for big-endian. So UTF-16 and
        // UTF-32, which are detected from the data, are decoded here, and the reader ignores the declaration.
        if(encoding is UnicodeEncoding or UTF32Encoding)
            return ParseString(encoding.GetString(bytes, bomLength, bytes.Length - bomLength));

        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, CreateReaderSettings());

        return ParseDocument(LoadDocument(reader));
    }

    /// <summary>Parses a XML property list from an input stream.</summary>
    /// <param name="str">The input stream pointing to the property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject Parse(Stream str) => Parse(PropertyListParser.ReadAll(str));

    /// <summary>Parses a XML property list from a string.</summary>
    /// <param name="value">The string pointing to the property list's data.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    public static NSObject ParseString(string value)
    {
        using var reader = XmlReader.Create(new StringReader(value), CreateReaderSettings());

        return ParseDocument(LoadDocument(reader));
    }

    /// <summary>Parses a XML property list from a text reader. The reader is read to its end, but not closed.</summary>
    /// <param name="reader">The reader that provides the property list's text.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the XML document is not a valid property list.</exception>
    public static NSObject Parse(TextReader reader)
    {
        if(reader == null) throw new ArgumentNullException(nameof(reader));

        using var xmlReader = XmlReader.Create(reader, CreateReaderSettings());

        return ParseDocument(LoadDocument(xmlReader));
    }

    /// <summary>Parses a XML property list from a XML document.</summary>
    /// <param name="doc">The XML document.</param>
    /// <returns>The root object of the property list. This is usually a NSDictionary but can also be a NSArray.</returns>
    /// <exception cref="PropertyListFormatException">When the XML document is not a valid property list.</exception>
    public static NSObject Parse(XmlDocument doc)
    {
        if(doc == null) throw new ArgumentNullException(nameof(doc));

        return ParseDocument(doc);
    }

    /// <summary>
    ///     Creates the settings for reading property lists. The document type definition is ignored, so that neither
    ///     external resources are loaded nor entities are expanded.
    /// </summary>
    static XmlReaderSettings CreateReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Ignore,
        XmlResolver   = null
    };

    static XmlDocument LoadDocument(XmlReader reader)
    {
        var doc = new LineInfoDocument
        {
            XmlResolver = null
        };

        doc.Load(reader);

        return doc;
    }

    /// <summary>A XML document whose elements know the line and the position at which they were read.</summary>
    sealed class LineInfoDocument : XmlDocument
    {
        IXmlLineInfo lineInfo;

        public override void Load(XmlReader reader)
        {
            lineInfo = reader as IXmlLineInfo;

            try
            {
                base.Load(reader);
            }
            finally
            {
                lineInfo = null;
            }
        }

        public override XmlElement CreateElement(string prefix, string localName, string namespaceURI)
        {
            var element = new LineInfoElement(prefix, localName, namespaceURI, this);

            if(lineInfo?.HasLineInfo() != true) return element;

            element.LineNumber   = lineInfo.LineNumber;
            element.LinePosition = lineInfo.LinePosition;

            return element;
        }
    }

    sealed class LineInfoElement : XmlElement, IXmlLineInfo
    {
        internal LineInfoElement(string prefix, string localName, string namespaceURI, XmlDocument doc) :
            base(prefix, localName, namespaceURI, doc) {}

        public bool HasLineInfo() => LineNumber > 0;

        public int LineNumber { get; set; }

        public int LinePosition { get; set; }
    }

    /// <summary>Parses the XML document by generating the appropriate NSObjects for each XML node.</summary>
    /// <returns>The root NSObject of the property list contained in the XML document.</returns>
    /// <param name="doc">The XML document.</param>
    static NSObject ParseDocument(XmlDocument doc)
    {
        XmlNode docType = doc.ChildNodes.OfType<XmlNode>().SingleOrDefault(n => n.NodeType == XmlNodeType.DocumentType);

        if(docType == null)
        {
            if(doc.DocumentElement != null && !doc.DocumentElement.Name.Equals("plist"))
                throw new PropertyListFormatException("The given XML document is not a property list.");
        }
        else if(!docType.Name.Equals("plist"))
            throw new PropertyListFormatException("The given XML document is not a property list.");

        XmlNode rootNode;
        string  xpath = "";

        if(doc.DocumentElement is { Name: "plist" })
        {
            //Root element wrapped in plist tag
            List<XmlNode> rootNodes = FilterElementNodes(doc.DocumentElement.ChildNodes);

            rootNode = rootNodes.Count switch
                       {
                           0 => throw new
                                    PropertyListFormatException("The given XML property list has no root element!"),
                           1 => rootNodes[0],
                           _ => throw new
                                    PropertyListFormatException("The given XML property list has more than one root element!")
                       };

            xpath = "/plist";
        }
        else

            //Root NSObject not wrapped in plist-tag
            rootNode = doc.DocumentElement;

        if(rootNode == null) throw new PropertyListFormatException("The given XML property list has no root element!");

        return ParseObject(rootNode, xpath + "/" + rootNode.Name, 1);
    }

    /// <summary>Parses a node in the XML structure and returns the corresponding NSObject</summary>
    /// <returns>The corresponding NSObject.</returns>
    /// <param name="n">The XML node.</param>
    static NSObject ParseObject(XmlNode n, string xpath, int depth)
    {
        var lineInfo = n as IXmlLineInfo;

        var location = lineInfo?.HasLineInfo() == true
                           ? new XmlLocationInformation(xpath, lineInfo.LineNumber, lineInfo.LinePosition)
                           : new XmlLocationInformation(xpath, -1, -1);

        if(depth > PropertyListParser.MAX_NESTING_DEPTH)
            throw new PropertyListFormatException(PropertyListParser.NESTING_DEPTH_EXCEEDED_MESSAGE, location);

        NSObject result;

        try
        {
            result = ParseObjectContent(n, xpath, depth);
        }
        catch(PropertyListFormatException ex) when (ex.SetLocationIfUnknown(location))
        {
            throw; // Never reached, the filter does not catch
        }
        catch(Exception ex) when (ex is not PropertyListFormatException)
        {
            string where = location.HasLineInformation
                               ? $"{xpath} (line {location.LineNumber}, column {location.ColumnNumber})"
                               : xpath;

            throw new PropertyListFormatException($"The {n.Name} node at {where} could not be parsed.", location, ex);
        }

        if(result != null) result.LocationInformation = location;

        return result;
    }

    static NSObject ParseObjectContent(XmlNode n, string xpath, int depth)
    {
        switch(n.Name)
        {
            // Special case for UID values
            case "dict" when n.ChildNodes.Count        == 2         &&
                             n.ChildNodes[0].Name      == "key"     &&
                             n.ChildNodes[0].InnerText == "CF$UID"  &&
                             n.ChildNodes[1].Name      == "integer" &&
                             uint.TryParse(n.ChildNodes[1].InnerText, out uint uidValue):
                return new UID(uidValue);
            case "dict":
            {
                var           dict     = new NSDictionary();
                List<XmlNode> children = FilterElementNodes(n.ChildNodes);

                for(int i = 0; i < children.Count; i += 2)
                {
                    XmlNode key = children[i];

                    if(i + 1 >= children.Count)
                    {
                        throw new PropertyListFormatException($"The dict node at {xpath} contains a key without a value.");
                    }

                    XmlNode val = children[i + 1];

                    string keyString = GetNodeTextContents(key);

                    dict.Add(keyString, ParseObject(val, $"{xpath}/*[{i + 2}]", depth + 1));
                }

                return dict;
            }
            case "array":
            {
                List<XmlNode> children = FilterElementNodes(n.ChildNodes);
                var           array    = new NSArray(children.Count);

                for(int i = 0; i < children.Count; i++)
                    array.Add(ParseObject(children[i], $"{xpath}/*[{i + 1}]", depth + 1));

                return array;
            }
            case "true":
                return new NSNumber(ValuePreprocessor.Preprocess(true, ValuePreprocessor.Type.BOOL));
            case "false":
                return new NSNumber(ValuePreprocessor.Preprocess(false, ValuePreprocessor.Type.BOOL));
            case "integer":
                return new NSNumber(ValuePreprocessor.Preprocess(GetNodeTextContents(n),
                                                                 ValuePreprocessor.Type.INTEGER),
                                    NSNumber.INTEGER);
            case "real":
                return new NSNumber(ValuePreprocessor.Preprocess(GetNodeTextContents(n),
                                                                 ValuePreprocessor.Type.FLOATING_POINT),
                                    NSNumber.REAL);
            case "string":
                return new NSString(ValuePreprocessor.Preprocess(GetNodeTextContents(n),
                                                                 ValuePreprocessor.Type.STRING));
            case "data":
                return new NSData(ValuePreprocessor.Preprocess(GetNodeTextContents(n), ValuePreprocessor.Type.DATA));
            default:
                return n.Name.Equals("date")
                           ? new NSDate(ValuePreprocessor.Preprocess(GetNodeTextContents(n),
                                                                     ValuePreprocessor.Type.DATE))
                           : null;
        }
    }

    /// <summary>Returns all element nodes that are contained in a list of nodes.</summary>
    /// <returns>The sublist containing only nodes representing actual elements.</returns>
    /// <param name="list">The list of nodes to search.</param>
    static List<XmlNode> FilterElementNodes(XmlNodeList list)
    {
        List<XmlNode> result = [];

        foreach(XmlNode child in list)
            if(child.NodeType == XmlNodeType.Element) result.Add(child);

        return result;
    }

    /// <summary>
    ///     Returns a node's text content. This method will return the text value represented by the node's direct
    ///     children. If the given node is a TEXT or CDATA node, then its value is returned.
    /// </summary>
    /// <returns>The node's text content.</returns>
    /// <param name="n">The node.</param>
    static string GetNodeTextContents(XmlNode n)
    {
        if(n.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
        {
            string content = n.Value; //This concatenates any adjacent text/cdata/entity nodes

            return content ?? "";
        }

        if(!n.HasChildNodes) return "";

        XmlNodeList children = n.ChildNodes;

        foreach(XmlNode child in children)

            //Skip any non-text nodes, like comments or entities
        {
            if(child.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
            {
                string content = child.Value; //This concatenates any adjacent text/cdata/entity nodes

                return content ?? "";
            }
        }

        return "";
    }
}