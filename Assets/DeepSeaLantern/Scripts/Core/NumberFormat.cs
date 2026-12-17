// 深海ランタン — 数の表し方（万・億・兆 / K・M・B / 指数）
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DeepSeaLantern.Core
{
    public static class NumberFormat
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static readonly string[] JP = { "", "万", "億", "兆", "京", "垓", "𥝱", "穣", "溝", "澗", "正", "載", "極", "恒河沙", "阿僧祇", "那由他", "不可思議", "無量大数" };
        static readonly string[] EN = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc", "Ud", "Dd", "Td", "Qad", "Qid", "Sxd", "Spd", "Ocd", "Nod", "Vg" };

        static string Sig(double v) { return v < 10 ? v.ToString("F2", IC) : v < 100 ? v.ToString("F1", IC) : v.ToString("F0", IC); }
        static string Exp(double n) { return n.ToString("0.00e0", IC); }
        public static string Group(double n) { return Math.Floor(n).ToString("N0", IC); }

        public static string Fmt(double n, string mode, bool dec = false)
        {
            if (double.IsNaN(n)) return "0";
            if (double.IsInfinity(n)) return "∞";
            if (n < 0) return "-" + Fmt(-n, mode, dec);
            if (dec && n < 100)
            {
                double r = Math.Floor(n * 10) / 10;
                return r % 1 == 0 ? r.ToString("F0", IC) : r.ToString("F1", IC);
            }
            if (mode == "sci") return n < 1e6 ? Group(n) : Exp(n);
            if (mode == "en")
            {
                if (n < 1e3) return Math.Floor(n).ToString("F0", IC);
                int e3 = (int)Math.Floor(Math.Log10(n) / 3);
                if (e3 >= EN.Length) return Exp(n);
                double v3 = n / Math.Pow(1000, e3);
                if (v3 >= 999.95) { e3++; v3 /= 1000; if (e3 >= EN.Length) return Exp(n); }
                return Sig(v3) + EN[e3];
            }
            if (n < 1e4) return Group(n);
            int e4 = (int)Math.Floor(Math.Log10(n) / 4);
            if (e4 >= JP.Length) return Exp(n);
            double v = n / Math.Pow(1e4, e4);
            string s = v < 10 ? v.ToString("F3", IC) : v < 100 ? v.ToString("F2", IC) : v < 1000 ? v.ToString("F1", IC) : v.ToString("F0", IC);
            if (s == "10000") { e4++; s = "1.000"; if (e4 >= JP.Length) return Exp(n); }
            return s + JP[e4];
        }

        /// <summary>固定値向けに末尾の 0 を落とす（10.00億 → 10億）</summary>
        public static string Tidy(string s)
        {
            s = Regex.Replace(s, @"(\.\d*?)0+(\D*)$", "$1$2");
            s = Regex.Replace(s, @"\.(\D*)$", "$1");
            return s;
        }

        /// <summary>実績の説明文の {数} を表記に置き換える</summary>
        public static string Desc(string d, string mode)
        {
            return Regex.Replace(d, @"\{([0-9.eE+]+)\}", m => Tidy(Fmt(double.Parse(m.Groups[1].Value, IC), mode)));
        }

        public static string Time(double s)
        {
            long t = (long)Math.Floor(s);
            long h = t / 3600, m = t % 3600 / 60, x = t % 60;
            return h > 0 ? h + "時間" + (m > 0 ? m + "分" : "") : m > 0 ? m + "分" + (x > 0 ? x + "秒" : "") : x + "秒";
        }
    }
}
