using System.Text;

namespace JxcApi.Helpers;

public static class PdfHelper
{
    public static MemoryStream SetZoom(MemoryStream src, float zoom)
    {
        var bytes = src.ToArray();
        int catStart = -1;
        var catPattern = Encoding.ASCII.GetBytes("<</Type /Catalog");
        for (int i = 0; i < bytes.Length - catPattern.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < catPattern.Length; j++)
                if (bytes[i + j] != catPattern[j]) { match = false; break; }
            if (match) { catStart = i; break; }
        }
        if (catStart < 0) return src;

        int catClose = -1;
        for (int i = catStart; i < catStart + 100; i++)
            if (bytes[i] == 0x3E && bytes[i + 1] == 0x3E) { catClose = i; break; }
        if (catClose < 0) return src;

        var ascii = Encoding.ASCII.GetString(bytes);
        var pageIdx = ascii.IndexOf("/Type /Page");
        if (pageIdx < 0) pageIdx = ascii.IndexOf("/Type/Page");
        string pageObjNum = "1";
        if (pageIdx >= 0)
        {
            var objIdx = ascii.LastIndexOf(" 0 obj", pageIdx);
            if (objIdx >= 0)
            {
                var lf = ascii.LastIndexOf('\n', objIdx - 2);
                if (lf < 0) lf = ascii.LastIndexOf('\r', objIdx - 2);
                var candidate = ascii.Substring(lf + 1, objIdx - lf - 1).Trim();
                if (int.TryParse(candidate, out _)) pageObjNum = candidate;
            }
        }

        var zoomStr = zoom.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        var openAction = Encoding.ASCII.GetBytes($"/OpenAction [{pageObjNum} 0 R /XYZ null null {zoomStr}]");
        var result = new byte[bytes.Length + openAction.Length];
        Array.Copy(bytes, 0, result, 0, catClose);
        Array.Copy(openAction, 0, result, catClose, openAction.Length);
        Array.Copy(bytes, catClose, result, catClose + openAction.Length, bytes.Length - catClose);
        return new MemoryStream(result);
    }
}
