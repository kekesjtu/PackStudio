using System.Globalization;
using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

/// <summary>PACK 去球文件按左上角起算的「列x行」列出保留位置，方案保存同方向的去除位置。</summary>
public static class PackBallList
{
    public static JArray Parse(string text, int rows, int columns)
    {
        if (rows is < 1 or > 300 || columns is < 1 or > 300)
            throw new FormatException("请先将 BGA 焊球的行数和列数设为 1 到 300 之间的整数。");

        using var source = new StringReader(text);
        if (source.ReadLine() is not { Length: > 0 } line)
            throw new FormatException("文件为空。请列出需要保留的焊球，例如 0x0:1x0:4x1。");
        if (source.ReadLine() != null)
            throw new FormatException("保留名单应为单行，各位置用英文冒号分隔，例如 0x0:1x0:4x1。");

        var retained = new bool[rows, columns];
        int index = 0;
        foreach (var range in line.AsSpan().Split(':'))
        {
            index++;
            var entry = line.AsSpan(range);
            int x = entry.IndexOf('x');
            if (x <= 0 || !Index(entry[..x], out int column) || !Index(entry[(x + 1)..], out int row))
                throw new FormatException($"第 {index} 项格式错误。请使用从 0 开始的「列x行」和英文冒号，例如 0x0:1x0:4x1。");
            if (column >= columns || row >= rows)
                throw new FormatException($"第 {index} 项 {column}x{row} 越界。列号应为 0~{columns - 1}，行号应为 0~{rows - 1}。");
            if (retained[row, column])
                throw new FormatException($"第 {index} 项 {column}x{row} 重复。每个焊球只需列出一次。");
            retained[row, column] = true;
        }

        var omitted = new JArray();
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
                if (!retained[row, column])
                    omitted.Add(new JObject { ["row"] = row, ["column"] = column });
        return omitted;
    }

    static bool Index(ReadOnlySpan<char> value, out int result) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) &&
        !value.ContainsAnyExceptInRange('0', '9');
}
