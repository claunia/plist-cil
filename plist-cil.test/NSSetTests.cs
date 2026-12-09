// plist-cil - An open source library to parse and generate property lists for .NET
// Copyright (C) 2015-2026 Natalia Portillo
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
using System.Diagnostics;
using System.Linq;
using System.Text;
using Claunia.PropertyList;
using Xunit;

namespace plistcil.test;

public class NSSetTests
{
    /// <summary>Nulls passed to the constructor must be stored the same way <see cref="NSSet.AddObject" /> does.</summary>
    [Fact]
    public void Init_ArrayContainingNull_TreatsNullLikeAddObject()
    {
        var set = new NSSet(new NSString("a"), null);

        Assert.True(set.ContainsObject(null));
        set.AddObject(null);
        Assert.Equal(2,                                    set.Count);
        Assert.Equal(new NSSet(new NSString("a"), null), set);
    }

    [Fact]
    public void AnyObject_OnlyObjectIsNull_ReturnsNull()
    {
        var set = new NSSet();
        set.AddObject(null);

        Assert.Null(set.AnyObject());
        Assert.Null(set.AllObjects()[0]);
    }

    /// <summary>Nested containers only contribute their size to an element's hash, so all of these collide.</summary>
    [Fact]
    public void AddObject_ManyElementsWithEqualHashes_KeepsDistinctElementsOnly()
    {
        const int count = 20000;
        var       set   = new NSSet();

        for(int round = 0; round < 2; round++)
            for(int i = 0; i < count; i++)
                set.AddObject(new NSArray(new NSArray(new NSNumber(i))));

        Assert.Equal(count, set.Count);

        for(int i = 0; i < count; i++) Assert.True(set.ContainsObject(new NSArray(new NSArray(new NSNumber(i)))));
    }

    /// <summary>
    ///     These arrays all have the same hash as set elements, so the set tells them apart by comparing them. Null values
    ///     have to compare the same way in both directions for that to work.
    /// </summary>
    [Fact]
    public void AddObject_ElementsWithEqualHashesContainingNull_KeepsDistinctElementsOnly()
    {
        List<int[]> shapes = [];

        for(int length = 1; length <= 4; length++)
            for(int code = 0; code < Math.Pow(3, length); code++)
                shapes.Add([length, code]);

        var random = new Random(1);

        for(int run = 0; run < 20; run++)
        {
            shapes = shapes.OrderBy(_ => random.Next()).ToList();
            var set = new NSSet();

            for(int round = 0; round < 2; round++)
                foreach(int[] shape in shapes)
                    set.AddObject(ArrayOfNullsAndEmptyContainers(shape[0], shape[1]));

            Assert.Equal(shapes.Count, set.Count);

            foreach(int[] shape in shapes)
                Assert.True(set.ContainsObject(ArrayOfNullsAndEmptyContainers(shape[0], shape[1])));
        }
    }

    static NSArray ArrayOfNullsAndEmptyContainers(int length, int code)
    {
        var elements = new NSObject[length];

        for(int i = 0; i < length; i++, code /= 3)
        {
            elements[i] = (code % 3) switch
                          {
                              0 => null,
                              1 => new NSArray(),
                              _ => new NSDictionary()
                          };
        }

        return new NSArray(elements);
    }

    [Fact]
    public void AddObject_NullTwiceToOrderedSetWithArrays_KeepsOneNull()
    {
        var set = new NSSet(true);
        set.AddObject(null);
        set.AddObject(new NSArray(new NSNumber(1)));
        set.AddObject(new NSArray(new NSNumber(1), new NSNumber(2)));
        set.AddObject(null);

        Assert.Equal(3, set.Count);
    }

    /// <summary>The set must not compare a new string with every string that it already contains.</summary>
    [Fact]
    public void AddObject_ManyStrings_DoesNotCompareEachWithAllOthers()
    {
        const int count     = 1 << 16;
        var       set       = new NSSet();
        var       stopwatch = Stopwatch.StartNew();

        for(int i = 0; i < count; i++)
        {
            var builder = new StringBuilder();

            for(int bit = 0; bit < 16; bit++) builder.Append((i >> bit & 1) == 0 ? "Aa" : "BB");

            set.AddObject(new NSString(builder.ToString()));
        }

        Assert.Equal(count, set.Count);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Adding took {stopwatch.Elapsed}");
    }

    /// <summary>
    ///     An ordered set sorts its elements, which must not fail for elements of any type (Issue #80).
    /// </summary>
    [Fact]
    public void AddObject_OrderedSetOfAllTypes_SortsByTypeAndValue()
    {
        var set = new NSSet(true);
        set.AddObject(new UID(42u));
        set.AddObject(new NSString("b"));
        set.AddObject(new NSData([1, 2]));
        set.AddObject(new NSDate(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        set.AddObject(new NSDictionary());
        set.AddObject(new NSArray(new NSNumber(1)));
        set.AddObject(new NSSet(new NSNumber(1)));
        set.AddObject(new NSNumber(2));
        set.AddObject(null);
        set.AddObject(new NSString("a"));
        set.AddObject(new UID(1u));

        Assert.Equal(new[]
                     {
                         typeof(NSArray), typeof(NSData), typeof(NSDate), typeof(NSDictionary), null, typeof(NSNumber),
                         typeof(NSSet), typeof(NSString), typeof(NSString), typeof(UID), typeof(UID)
                     },
                     set.AllObjects().Select(o => o?.GetType()));

        Assert.Equal(new NSString("a"), set.AllObjects()[7]);
        Assert.Equal(new UID(1u),       set.AllObjects()[9]);
    }

    [Fact]
    public void Equals_SetsWithEqualElementsInAnyOrder_AreEqual()
    {
        var a = new NSSet(new NSString("a"), new NSNumber(1), new NSArray(new NSString("b")));
        var b = new NSSet(new NSArray(new NSString("b")), new NSNumber(1), new NSString("a"));

        Assert.True(a.Equals((object)b));
        Assert.True(a.Equals((NSObject)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals(new NSSet(new NSString("a"))));
    }

    [Fact]
    public void RemoveObject_RemovesEqualObject()
    {
        var set = new NSSet(true, new NSString("b"), new NSString("a"));
        set.RemoveObject(new NSString("b"));

        Assert.Equal(new NSObject[] { new NSString("a") }, set.AllObjects());
        Assert.False(set.ContainsObject(new NSString("b")));
    }
}
