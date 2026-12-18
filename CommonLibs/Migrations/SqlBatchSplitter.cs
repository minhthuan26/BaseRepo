using System.Text;

namespace CommonLibs.Migrations;

/// <summary>
/// Tách nội dung script SQL thành các batch dựa trên dòng phân tách GO.
/// </summary>
public static class SqlBatchSplitter
{
    /// <summary>
    /// Tách script theo các dòng mà sau khi Trim() đúng bằng "GO" (không phân biệt hoa thường), bỏ qua batch rỗng.
    /// Lưu ý: không xử lý GO nằm trong chuỗi ký tự hoặc block comment nhiều dòng (script migration không được viết như vậy).
    /// </summary>
    public static IReadOnlyList<string> Split(string sqlContent)
    {
        if (string.IsNullOrWhiteSpace(sqlContent))
        {
            return Array.Empty<string>();
        }

        var batches = new List<string>();
        var currentBatch = new StringBuilder();

        using var reader = new StringReader(sqlContent);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.Equals(line.Trim(), "GO", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchIfNotEmpty(batches, currentBatch);
                currentBatch.Clear();
            }
            else
            {
                currentBatch.AppendLine(line);
            }
        }

        AddBatchIfNotEmpty(batches, currentBatch);
        return batches;
    }

    private static void AddBatchIfNotEmpty(List<string> batches, StringBuilder batchBuilder)
    {
        string batch = batchBuilder.ToString().Trim();
        if (!string.IsNullOrEmpty(batch))
        {
            batches.Add(batch);
        }
    }
}
