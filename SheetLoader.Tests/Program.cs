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

    private static void Reject(Action action)
    {
        s_checks++;
        try
        {
            action();
        }
        catch (InvalidDataException)
        {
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
        Equal("[\"ko\",\"en\",\"jp\"]", files["_support_.txt"]);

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
        Console.WriteLine($"Passed {s_checks} checks.");
    }
}
