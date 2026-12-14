using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// Minimal PDF writer: one page per result, with its JPEG photo. ASCII text only.
public class ResultRow
{
    public string id, verdict, time;
    public float score;
    public byte[] jpg;       // square photo, 224 x 224
}

public static class PdfReport
{
    public static void Save(string path, string partId, List<ResultRow> rows)
    {
        var s = new MemoryStream();
        var offsets = new List<long>();
        void Raw(string t) { var b = Encoding.ASCII.GetBytes(t); s.Write(b, 0, b.Length); }
        void Obj(string body) { offsets.Add(s.Position); Raw($"{offsets.Count} 0 obj\n{body}\nendobj\n"); }
        void Stream(string dict, byte[] data)
        {
            offsets.Add(s.Position);
            Raw($"{offsets.Count} 0 obj\n<< {dict} /Length {data.Length} >>\nstream\n");
            s.Write(data, 0, data.Length);
            Raw("\nendstream\nendobj\n");
        }

        Raw("%PDF-1.4\n");
        // 1 catalog, 2 page list, 3 font, then 3 objects per page
        var kids = new StringBuilder();
        for (int i = 0; i < rows.Count; i++) kids.Append($"{4 + i * 3} 0 R ");
        Obj("<< /Type /Catalog /Pages 2 0 R >>");
        Obj($"<< /Type /Pages /Count {rows.Count} /Kids [{kids}] >>");
        Obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");

        for (int i = 0; i < rows.Count; i++)
        {
            ResultRow r = rows[i];
            int page = 4 + i * 3;
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] " +
                $"/Resources << /Font << /F 3 0 R >> /XObject << /Im {page + 2} 0 R >> >> " +
                $"/Contents {page + 1} 0 R >>");
            string score = r.score.ToString("0.00", CultureInfo.InvariantCulture);
            string text =
                "BT /F 14 Tf 60 780 Td 20 TL " +
                $"(Inspection report - part {Clean(partId)}) Tj T* " +
                $"(Checkpoint: {Clean(r.id)}) Tj T* (Result: {Clean(r.verdict)}) Tj T* " +
                $"(AI probability present: {score}) Tj T* (Time: {Clean(r.time)}) Tj ET\n" +
                "q 300 0 0 300 60 360 cm /Im Do Q";
            Stream("", Encoding.ASCII.GetBytes(text));
            Stream("/Type /XObject /Subtype /Image /Width 224 /Height 224 " +
                   "/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode", r.jpg);
        }

        long xref = s.Position;
        Raw($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (long o in offsets) Raw($"{o:D10} 00000 n \n");
        Raw($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        File.WriteAllBytes(path, s.ToArray());
    }

    static string Clean(string t) =>
        t.Replace("\\", "").Replace("(", "[").Replace(")", "]");
}
