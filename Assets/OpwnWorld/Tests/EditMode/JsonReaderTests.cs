using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The reader and writer every content file and every save goes through.</summary>
    public class JsonReaderTests
    {
        public enum Size { Small, Medium, Large }

        public class Box
        {
            public int count;
            public long big;
            public float ratio;
            public double amount;
            public bool open;
            public string label = "new";
            public Size size;
            public List<float> weights = new List<float>();
            public List<int> numbers;
            public List<string> words;
            public double[] samples;
            public Dictionary<string, string> notes = new Dictionary<string, string>();
            public Dictionary<string, long> counters;
            public Dictionary<string, Box> inside;
            public List<Size> sizes;
        }

        [Test]
        public void ValuesComeBackAsTheyWereWritten()
        {
            var box = new Box
            {
                count = int.MinValue, big = long.MinValue, ratio = 0.1f, amount = 1e300, open = true, label = "a \"b\"\n\t\\ \u0001 é", size = Size.Large,
                weights = new List<float> { 0f, 1f, -3f, 1.5f, 999999f, 1000000f, 1e7f, 16777216f, 3.4e38f, 1e-7f },
                numbers = new List<int> { 0, 9, 10, -1, int.MaxValue, int.MinValue },
                words = new List<string> { "", null, "a\tb" },
                samples = new[] { 0d, 0.5, 3d, 999999999d, 1e9, -1e15, 1.2345678901234567e19 },
                notes = new Dictionary<string, string> { { "k\n", "v\"\\" }, { "none", null } },
                counters = new Dictionary<string, long> { { "a", long.MaxValue }, { "b", -10 } },
                inside = new Dictionary<string, Box> { { "x", new Box { count = 3, size = Size.Medium } } },
                sizes = new List<Size> { Size.Small, Size.Large },
            };
            string json = Json.Serialize(box);
            var back = Json.Deserialize<Box>(json);
            Assert.AreEqual(json, Json.Serialize(back));
            Assert.AreEqual(int.MinValue, back.count);
            Assert.AreEqual(long.MinValue, back.big);
            Assert.AreEqual(0.1f, back.ratio);
            Assert.AreEqual(1e300, back.amount);
            Assert.AreEqual(box.label, back.label);
            CollectionAssert.AreEqual(box.weights, back.weights);
            CollectionAssert.AreEqual(box.numbers, back.numbers);
            CollectionAssert.AreEqual(box.words, back.words);
            CollectionAssert.AreEqual(box.samples, back.samples);
            Assert.AreEqual("v\"\\", back.notes["k\n"]);
            Assert.IsNull(back.notes["none"]);
            Assert.AreEqual(long.MaxValue, back.counters["a"]);
            Assert.AreEqual(Size.Medium, back.inside["x"].size);
            StringAssert.Contains("\"weights\":[0,1,-3,1.5,999999,1000000,", json, "whole numbers are written without a fraction");
            StringAssert.Contains("\"count\":-2147483648,\"big\":-9223372036854775808,", json);
        }

        [Test]
        public void WhatIsStillAsNewIsLeftOutAndComesBackTheSame()
        {
            Assert.AreEqual("{}", Json.Serialize(new Box()));
            var back = Json.Deserialize<Box>("{}");
            Assert.AreEqual("new", back.label);
            Assert.IsNotNull(back.weights);
            Assert.AreEqual("new", Json.Deserialize<Box>("{\"label\":null,\"count\":null}").label, "nothing written keeps what a new object starts with");
            Assert.IsNull(Json.Deserialize<Box>("null"));
        }

        [Test]
        public void LooselyWrittenContentStillReads()
        {
            var box = Json.Deserialize<Box>(" \n{ \"count\" : \"5\" , \"open\" : 1 , \"size\" : \"large\" , \"ratio\" : \"1.5\" , \"amount\" : 3 , \"big\" : 1e2 ,"
                + " \"weights\" : [ 1 , 2.5 , null , \"3\" ] , \"sizes\" : [ \"Medium\" , 2 ] , \"label\" : 7 , \"numbers\" : [ +7 , 2.0 ] }\n");
            Assert.AreEqual(5, box.count);
            Assert.IsTrue(box.open);
            Assert.AreEqual(Size.Large, box.size);
            Assert.AreEqual(1.5f, box.ratio);
            Assert.AreEqual(3d, box.amount);
            Assert.AreEqual(100L, box.big);
            CollectionAssert.AreEqual(new[] { 1f, 2.5f, 0f, 3f }, box.weights);
            CollectionAssert.AreEqual(new[] { Size.Medium, Size.Large }, box.sizes);
            Assert.AreEqual("7", box.label);
            CollectionAssert.AreEqual(new[] { 7, 2 }, box.numbers);
        }

        [Test]
        public void FieldsThisVersionDoesNotKnowArePassedOver()
        {
            var box = Json.Deserialize<Box>("{\"old\":{\"deep\":[1,{\"q\":\"}]\\\"\"},[[],{}]],\"t\":\"x\\\\\"},\"count\":4,\"gone\":\"a\\\"b\",\"n\":-1.5e-3,\"f\":false,\"z\":null,\"label\":\"kept\"}");
            Assert.AreEqual(4, box.count);
            Assert.AreEqual("kept", box.label);
        }

        public class Head { public int version; public string summary = ""; }
        public class Whole { public int version; public string summary = ""; public List<Box> state = new List<Box>(); }

        [Test]
        public void TheHeadOfABigFileReadsWithoutTheRest()
        {
            var whole = new Whole { version = 2, summary = "Alex, 30 anos" };
            for (int k = 0; k < 2000; k++) whole.state.Add(new Box { count = k + 1, label = "item \"" + k + "\" {[", words = new List<string> { "]}", "\\" } });
            string json = Json.Serialize(whole);
            var head = Json.Deserialize<Head>(json);
            Assert.AreEqual(2, head.version);
            Assert.AreEqual("Alex, 30 anos", head.summary);
        }

        [Test]
        public void BrokenTextIsRefused()
        {
            foreach (string text in new[] { "", "{", "{\"count\":}", "{\"count\":1,}", "{\"count\":1} x", "{\"weights\":[1,}", "{\"label\":\"abc}", "{\"size\":\"Huge\"}",
                         "{\"open\":\"x\"}", "{\"count\":99999999999}", "{\"old\":[1,2" })
                Assert.Catch<Exception>(() => Json.Deserialize<Box>(text), text);
        }
    }
}
