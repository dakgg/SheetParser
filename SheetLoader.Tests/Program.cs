using System;
using System.Collections.Generic;
using System.IO;
using SheetLoader;

internal class Program
{
    private static int s_checks;

    private static IList<IList<object>> Rows(params object[][] rows) => new List<IList<object>>(rows);

    private static Dictionary<string, IList<IList<object>>> Sheets(string name, IList<IList<object>> rows) =>
        new Dictionary<string, IList<IList<object>>> { [name] = rows };

    private static void Equal(string expected, string actual)
    {
        s_checks++;
        if (expected != actual)
        {
            throw new Exception($"Expected:\n{expected}\nActual:\n{actual}");
        }
    }

    private static void Reject(Action action, params string[] expectedDetails)
    {
        s_checks++;
        try
        {
            action();
        }
        catch (InvalidDataException error)
        {
            foreach (var detail in expectedDetails)
            {
                if (!error.Message.Contains(detail, StringComparison.Ordinal))
                {
                    throw new Exception($"Expected error to mention '{detail}'. Actual: {error.Message}");
                }
            }
            return;
        }
        throw new Exception("Expected InvalidDataException");
    }

    private static void Main()
    {
        var data = Sheets("base", Rows(
            new object[] { "id", "group", "question", "answer", "hint", "#ignored", "" },
            new object[] { "int", "int", "LocalizeString", "array<LocalizeString>", "localizestring" },
            new object[] { "#", "#", "description" },
            new object[] { 1, 2, "q1", "a1, a2,missing", "h1", "ignored" },
            new object[] { "#comment", 2, "skip" },
            new object[] { "", 2, "skip" },
            new object[] { 2, 2 },
            new object[] { 3, 2, "missing", "", "" }));
        var languages = Sheets("ko", Rows(
            new object[] { "key", "value" }, new object[] { "string", "string" },
            new object[] { "#", "#" }, new object[] { "q1", "질문, \"하나\"\n둘" },
            new object[] { "a1", "답1" }, new object[] { "a2", "답2" }, new object[] { "h1", "" }));
        // ProjectH headers and an entirely empty language still produce a fallback table.
        languages.Add("en", Rows(new object[] { "LocalizeKey", "LocalizeValue" },
            new object[] { "string", "string" }, new object[] { "q1", "Question" }));
        languages.Add("jp", Rows(new object[] { "key", "value" }, new object[] { "string", "string" }));
        languages.Add("#guide", null);
        var files = TableExporter.Build(data, languages);
        Equal("5", files.Count.ToString());
        Equal("id,group\n1,2\n2,2\n3,2\n", files["base.csv"]);
        Equal("id,question,answer,hint\n1,\"질문, \"\"하나\"\"\n둘\",\"답1,답2,missing\",h1\n2,,,\n3,missing,,\n",
            files[Path.Combine("ko", "base.csv")]);
        Equal("id,question,answer,hint\n1,Question,\"a1,a2,missing\",h1\n2,,,\n3,missing,,\n",
            files[Path.Combine("en", "base.csv")]);
        Equal("id,question,answer,hint\n1,q1,\"a1,a2,missing\",h1\n2,,,\n3,missing,,\n",
            files[Path.Combine("jp", "base.csv")]);
        Equal("[\"ko\",\"en\",\"jp\"]", files["support.txt"]);

        var empty = new Dictionary<string, IList<IList<object>>>();
        var legacy = Sheets("plain", Rows(new object[] { "id", "text", "#note" },
            new object[] { "one", "hello" }, new object[] { "two" }));
        Equal("id,text\none,hello\ntwo,\n", TableExporter.Build(legacy, empty)["plain.csv"]);
        Equal("id,text\none,hello\ntwo,\n", TableExporter.ToCsv(TableExporter.ToTable(legacy["plain"])));
        var typed = Sheets("plain", Rows(new object[] { "id", "text" }, new object[] { "int", "string" },
            new object[] { "#description" }, new object[] { 1, "string" }));
        Equal("id,text\n1,string\n", TableExporter.Build(typed, empty)["plain.csv"]);
        Equal("0", TableExporter.Build(Sheets("empty", null), empty).Count.ToString());
        Equal("0", TableExporter.Build(Sheets("empty", Rows(new object[] { "id" }, new object[] { "int" })), empty).Count.ToString());
        Equal("0", TableExporter.Build(Sheets("#guide", data["base"]), empty).Count.ToString());
        Reject(() => TableExporter.Build(data, empty));
        Reject(() => TableExporter.Build(data, Sheets("ko", Rows(new object[] { "key", "value" },
            new object[] { "q1", "a" }, new object[] { "q1", "b" }))));
        Reject(() => TableExporter.Build(data, Sheets("ko", Rows(new object[] { "wrong", "columns" }))));
        Reject(() => TableExporter.Build(data, Sheets("../ko", languages["ko"])));
        Reject(() => TableExporter.Build(Sheets("bad", Rows(new object[] { "id", "text" },
            new object[] { "LocalizeString", "string" }, new object[] { "q1", "value" })), languages));
        Reject(() => TableExporter.Build(Sheets("bad", Rows(new object[] { "id", "text" },
            new object[] { "int", "LocalizeString" }, new object[] { 1, "q1" }, new object[] { 1, "q1" })), languages));
        var collision = new Dictionary<string, IList<IList<object>>>(legacy) { ["PLAIN"] = legacy["plain"] };
        Reject(() => TableExporter.Build(collision, empty));
        CheckStrictValidation(data, languages);
        Console.WriteLine($"Passed {s_checks} checks.");
    }

    private static void CheckStrictValidation(
        IDictionary<string, IList<IList<object>>> data,
        IDictionary<string, IList<IList<object>>> languages)
    {
        var empty = new Dictionary<string, IList<IList<object>>>();
        var valid = Sheets("typed", Rows(
            new object[] { "id", "large", "#guide", "single", "real", "enabled", "steps", "label" },
            new object[] { " INT ", "long", "ignored", "float", "double", "Bool", "array<int>", "string" },
            new object[] { "#description", "", "", "", "", "", "", "", "comment outside the header" },
            new object[] { "-2147483648", "9223372036854775807", "ignored", "1.5", "-2e10", "TRUE", "1, -2", "005" },
            new object[] { "", "skip row" },
            new object[] { 2 },
            new object[] { 3, "", "", "", "", "false", "", "" }));
        Equal("id,large,single,real,enabled,steps,label\n-2147483648,9223372036854775807,1.5,-2e10,TRUE,\"1, -2\",005\n2,,,,,,\n3,,,,false,,\n",
            TableExporter.Build(valid, empty, strict: true)["typed.csv"]);
        var translated = TableExporter.Build(data, languages, strict: true);
        var legacy = TableExporter.Build(data, languages);
        foreach (var file in legacy)
        {
            Equal(file.Value, translated[file.Key]);
        }

        var untypedLanguage = Sheets("ko", Rows(
            new object[] { "key", "value" }, new object[] { "int", "정수" }));
        var localized = Sheets("base", Rows(
            new object[] { "id", "label" }, new object[] { "int", "LocalizeString" }, new object[] { 1, "int" }));
        Equal("id,label\n1,정수\n",
            TableExporter.Build(localized, untypedLanguage, strict: true)[Path.Combine("ko", "base.csv")]);
        Reject(() => TableExporter.Build(localized, Sheets("ko", Rows(
            new object[] { "key", "value" }, new object[] { "string", "bool" }, new object[] { "int", "maybe" })),
            strict: true), "ko!B3", "value", "bool");
        Reject(() => TableExporter.Build(localized, Sheets("ko", Rows(
            new object[] { "key", "value" }, new object[] { "key1", "번역", "outside" })),
            strict: true), "ko!C2", "ko!C1");

        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", " ID " })), empty, strict: true), "typed!B1", "typed!A1", "duplicate header");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", "label" })), empty, strict: true), "typed!A2", "id", "type");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", "label" }, new object[] { "innt", "strng" })),
            empty, strict: true), "typed!A2", "id", "type");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", "label" }, new object[] { "int" })),
            empty, strict: true), "typed!B2", "label", "type");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", "label" }, new object[] { "int", "decimal" })),
            empty, strict: true), "typed!B2", "label", "type");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id", "", "label" }, new object[] { "int", "", "string" }, new object[] { 1, "extra", "ok" })),
            empty, strict: true), "typed!B3", "typed!B1");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id" }, new object[] { "int", "string" })),
            empty, strict: true), "typed!B2", "typed!B1");
        Reject(() => TableExporter.Build(Sheets("typed", Rows(
            new object[] { "id" }, new object[] { "int" }, new object[] { "", "extra" })),
            empty, strict: true), "typed!B3", "typed!B1");
        var wideRow = new object[28];
        wideRow[0] = 1;
        wideRow[27] = "extra";
        Reject(() => TableExporter.Build(Sheets("typed", Rows(new object[] { "id" }, new object[] { "int" }, wideRow)),
            empty, strict: true), "typed!AB3", "typed!AB1");

        foreach (var (type, value) in new[]
        {
            ("int", "2.5"),
            ("int", "2147483648"),
            ("long", "-9223372036854775809"),
            ("float", "1e39"),
            ("double", "NaN"),
            ("double", "1e309"),
            ("bool", "1"),
            ("array<bool>", "true, maybe"),
            ("array<long>", "1,,2"),
        })
        {
            var invalid = Sheets("typed", Rows(new object[] { "id", "#note", "value" },
                new object[] { "int", "", type }, new object[] { 1, "skip", value }));
            Reject(() => TableExporter.Build(invalid, empty, strict: true), "typed!C3", "value", type);
            Equal($"id,value\n1,{TableExporter.ToCsv(new List<List<string>> { new List<string> { value } })}",
                TableExporter.Build(invalid, empty)["typed.csv"]);
        }
    }
}
