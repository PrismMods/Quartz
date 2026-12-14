using Newtonsoft.Json.Linq;
using Quartz.IO;
using static Asserts;
static class IOUtilsTests {
    public static void TestScalarReadsMatchLegacySemantics() {
        JObject obj = JObject.Parse("""
        {
          "boolVal": true,
          "intVal": 42,
          "negInt": -7,
          "floatVal": 0.85,
          "intAsFloat": 3,
          "doubleVal": 1.25,
          "strVal": "Quartz",
          "nullVal": null,
          "strInt": "123",
          "strBool": "true",
          "badInt": "notanint",
          "arrVal": [1, 2],
          "bigLong": 9999999999999
        }
        """);
        Assert(IOUtils.Read(obj, "boolVal", false) == true, "bool read");
        Assert(IOUtils.Read(obj, "intVal", 0) == 42, "int read");
        Assert(IOUtils.Read(obj, "negInt", 0) == -7, "negative int read");
        Assert(Math.Abs(IOUtils.Read(obj, "floatVal", 0f) - 0.85f) < 0.0001f, "float read");
        Assert(Math.Abs(IOUtils.Read(obj, "intAsFloat", 0f) - 3f) < 0.0001f, "int as float read");
        Assert(Math.Abs(IOUtils.Read(obj, "doubleVal", 0d) - 1.25d) < 0.0001d, "double read");
        Assert(Math.Abs(IOUtils.Read(obj, "intAsFloat", 0d) - 3d) < 0.0001d, "int as double read");
        Assert(IOUtils.Read(obj, "strVal", "fb") == "Quartz", "string read");
        Assert(IOUtils.Read(obj, "nullVal", "fb") == null, "null token yields null for string like Value<string>");
        Assert(IOUtils.Read(obj, "strInt", 0) == 123, "string-encoded int falls back cleanly");
        Assert(IOUtils.Read(obj, "strBool", false) == true, "string-encoded bool falls back cleanly");
        Assert(IOUtils.Read(obj, "badInt", 99) == 99, "bad int returns fallback");
        Assert(IOUtils.Read(obj, "arrVal", 55) == 55, "array returns fallback for int");
        Assert(IOUtils.Read(obj, "bigLong", 11) == 11, "overflowing long returns fallback for int");
        Assert(IOUtils.Read(obj, "missing", true) == true, "missing bool returns fallback");
        Assert(IOUtils.Read(obj, "missing", 77) == 77, "missing int returns fallback");
        Assert(IOUtils.Read(obj, "missing", 2.5f) == 2.5f, "missing float returns fallback");
        Assert(IOUtils.Read(obj, "missing", "fb") == "fb", "missing string returns fallback");
    }
    public static void TestScalarReadsAreAllocationFree() {
        JObject obj = JObject.Parse("{\"Active\":true,\"Count\":42,\"Scale\":0.85,\"Opacity\":1,\"Name\":\"Quartz\"}");
        long bytes = Alloc.BytesPerOp(() => {
            Alloc.Consume(IOUtils.Read(obj, "Active", false));
            Alloc.Consume(IOUtils.Read(obj, "Count", 0));
            Alloc.Consume(IOUtils.Read(obj, "Scale", 1f));
            Alloc.Consume(IOUtils.Read(obj, "Opacity", 1f));
            Alloc.Consume(IOUtils.Read(obj, "Name", ""));
        });
        Assert(bytes == 0, "typed IOUtils.Read fast paths must not allocate, measured " + bytes + " B/op");
    }
}
