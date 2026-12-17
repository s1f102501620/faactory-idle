// 深海ランタン — セーブデータ（ブラウザ版と同じ形のJSON。書き出し文字列も互換）
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DeepSeaLantern.Core
{
    public static class SaveCodec
    {
        // ---------- state -> json ----------
        static Dictionary<string, object> Set(HashSet<string> h)
        {
            var d = new Dictionary<string, object>();
            foreach (var k in h) d[k] = 1.0;
            return d;
        }

        public static string ToJson(GameState S)
        {
            var o = new Dictionary<string, object>();
            o["v"] = 1.0; o["lux"] = S.lux; o["run"] = S.run; o["life"] = S.life;
            o["own"] = S.own.Select(x => (object)(double)x).ToList();
            o["ups"] = Set(S.ups); o["ach"] = Set(S.ach); o["tree"] = Set(S.tree);
            o["pE"] = S.pE; o["pS"] = S.pS; o["dives"] = (double)S.dives; o["clicks"] = (double)S.clicks; o["runClicks"] = (double)S.runClicks;
            o["clickLux"] = S.clickLux; o["gold"] = (double)S.gold; o["burst"] = (double)S.burst;
            o["t0"] = S.t0; o["tRun"] = S.tRun; o["last"] = S.last; o["play"] = S.play; o["maxLps"] = S.maxLps; o["bestRun"] = S.bestRun;
            o["fx"] = new Dictionary<string, object> { { "f", S.fx.f }, { "fm", S.fx.fm }, { "c", S.fx.c } };
            o["auto"] = new Dictionary<string, object> { { "u", S.auto.u }, { "p", S.auto.p } };
            o["set"] = new Dictionary<string, object> {
                { "fmt", S.set.fmt }, { "snd", S.set.snd }, { "fx", S.set.fx }, { "bgm", S.set.bgm }, { "vol", S.set.vol },
                { "amt", S.set.amt }, { "tab", S.set.tab }, { "skin", S.set.skin } };
            o["nextGold"] = S.nextGold; o["ch"] = S.ch ?? ""; o["chDone"] = Set(S.chDone);
            o["end"] = S.end; o["endPlay"] = S.endPlay; o["maxBuy"] = (double)S.maxBuy; o["miss"] = (double)S.miss;
            o["pl"] = S.pl.Select(x => x).Cast<object>().ToList();
            o["pmax"] = S.pmax.Select(x => (object)(double)x).ToList();
            if (S.req != null)
            {
                var r = new Dictionary<string, object> { { "k", S.req.k }, { "t0", S.req.t0 }, { "goal", S.req.goal } };
                if (S.req.k == "own") r["i"] = (double)S.req.i; else r["base"] = S.req.@base;
                o["req"] = r;
            }
            else o["req"] = null;
            o["reqNext"] = S.reqNext; o["reqN"] = (double)S.reqN;
            o["sE"] = S.sE; o["sS"] = S.sS; o["loops"] = (double)S.loops; o["cons"] = Set(S.cons); o["lb"] = (double)S.lb; o["lh"] = (double)S.lh;
            o["seenP"] = (double)S.seenP; o["rb"] = (double)S.rb; o["miss"] = (double)S.miss;
            o["dlog"] = S.dlog.Select(x => (object)new List<object> { (double)x.n, x.sec, x.g, x.run, x.ch ?? "" }).ToList();
            o["rg"] = Rogue.ToObj(S.rg); // Unity版だけの項目（ブラウザ版は知らない項目を無視する）
            return MiniJson.Write(o);
        }

        // ---------- json -> state ----------
        static double Num(Dictionary<string, object> o, string k, double def = 0)
        {
            object v; if (!o.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            if (v is bool) return (bool)v ? 1 : 0;
            double r; return double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r) ? r : def;
        }
        static string Str(Dictionary<string, object> o, string k, string def)
        {
            object v; if (!o.TryGetValue(k, out v) || v == null) return def;
            return v as string ?? def;
        }
        static bool Bool(Dictionary<string, object> o, string k, bool def)
        {
            object v; if (!o.TryGetValue(k, out v) || v == null) return def;
            if (v is bool) return (bool)v;
            if (v is double) return (double)v != 0;
            return def;
        }
        static HashSet<string> HSet(Dictionary<string, object> o, string k)
        {
            var h = new HashSet<string>();
            object v; if (!o.TryGetValue(k, out v)) return h;
            var d = v as Dictionary<string, object>;
            if (d == null) return h;
            foreach (var kv in d)
            {
                bool on = kv.Value is bool ? (bool)kv.Value : kv.Value is double ? (double)kv.Value != 0 : kv.Value != null;
                if (on) h.Add(kv.Key);
            }
            return h;
        }
        static List<object> Arr(Dictionary<string, object> o, string k)
        {
            object v; o.TryGetValue(k, out v); return v as List<object>;
        }
        static double AsNum(object v) { return v is double ? (double)v : 0; }

        public static GameState FromJson(string json, double now)
        {
            var o = MiniJson.Parse(json) as Dictionary<string, object>;
            if (o == null) throw new FormatException("not an object");
            var own = Arr(o, "own");
            if (own == null || !o.ContainsKey("life")) throw new FormatException("bad save");
            var S = GameCore.NewState(now);
            S.lux = Num(o, "lux"); S.run = Num(o, "run"); S.life = Num(o, "life");
            S.own = own.Select(x => (long)AsNum(x)).ToArray();
            S.ups = HSet(o, "ups"); S.ach = HSet(o, "ach"); S.tree = HSet(o, "tree");
            S.pE = Num(o, "pE"); S.pS = Num(o, "pS"); S.dives = (int)Num(o, "dives"); S.clicks = (long)Num(o, "clicks"); S.runClicks = (long)Num(o, "runClicks");
            S.clickLux = Num(o, "clickLux"); S.gold = (int)Num(o, "gold"); S.burst = (int)Num(o, "burst");
            S.t0 = Num(o, "t0", now); S.tRun = Num(o, "tRun", now); S.last = Num(o, "last", now); S.play = Num(o, "play"); S.maxLps = Num(o, "maxLps"); S.bestRun = Num(o, "bestRun");
            object fx; if (o.TryGetValue("fx", out fx) && fx is Dictionary<string, object>)
            {
                var f = (Dictionary<string, object>)fx; S.fx.f = Num(f, "f"); S.fx.fm = Num(f, "fm", 1); S.fx.c = Num(f, "c");
            }
            object au; if (o.TryGetValue("auto", out au) && au is Dictionary<string, object>)
            {
                var a = (Dictionary<string, object>)au; S.auto.u = Bool(a, "u", false); S.auto.p = Bool(a, "p", false);
            }
            object st; if (o.TryGetValue("set", out st) && st is Dictionary<string, object>)
            {
                var s = (Dictionary<string, object>)st;
                S.set.fmt = Str(s, "fmt", "jp"); S.set.snd = Bool(s, "snd", true); S.set.fx = Bool(s, "fx", true); S.set.bgm = Bool(s, "bgm", true);
                S.set.vol = Num(s, "vol", 0.7); S.set.amt = Str(s, "amt", "1"); S.set.tab = Str(s, "tab", "life"); S.set.skin = Str(s, "skin", "auto");
            }
            S.nextGold = Num(o, "nextGold", now + 45000); S.ch = Str(o, "ch", ""); S.chDone = HSet(o, "chDone");
            S.end = Num(o, "end"); S.endPlay = Num(o, "endPlay"); S.maxBuy = (long)Num(o, "maxBuy"); S.miss = (int)Num(o, "miss");
            var pl = Arr(o, "pl"); if (pl != null) S.pl = pl.Select(AsNum).ToArray();
            var pmax = Arr(o, "pmax"); if (pmax != null) S.pmax = pmax.Select(x => (long)AsNum(x)).ToArray();
            object rq; if (o.TryGetValue("req", out rq) && rq is Dictionary<string, object>)
            {
                var r = (Dictionary<string, object>)rq;
                S.req = new Request { k = Str(r, "k", "lux"), t0 = Num(r, "t0", now), goal = Num(r, "goal", 100), i = (int)Num(r, "i"), @base = Num(r, "base") };
            }
            S.reqNext = Num(o, "reqNext"); S.reqN = (int)Num(o, "reqN");
            S.sE = Num(o, "sE"); S.sS = Num(o, "sS"); S.loops = (int)Num(o, "loops"); S.cons = HSet(o, "cons"); S.lb = (int)Num(o, "lb"); S.lh = (int)Num(o, "lh");
            S.seenP = (int)Num(o, "seenP"); S.rb = (int)Num(o, "rb");
            var dl = Arr(o, "dlog");
            if (dl != null)
                foreach (var x in dl)
                {
                    var e = x as List<object>; if (e == null || e.Count < 4) continue;
                    S.dlog.Add(new DiveLog { n = (int)AsNum(e[0]), sec = AsNum(e[1]), g = AsNum(e[2]), run = AsNum(e[3]), ch = e.Count > 4 ? (e[4] as string ?? "") : "" });
                }
            object rg; if (o.TryGetValue("rg", out rg)) S.rg = Rogue.FromObj(rg);
            return GameCore.FixState(S, now);
        }

        // ---------- export strings (browser compatible: "SKL1:" + base64(utf8 json)) ----------
        public static string Export(GameState S)
        {
            return "SKL1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(ToJson(S)));
        }

        public static GameState Import(string s, double now)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("SKL1:")) s = s.Substring(5);
            string json = Encoding.UTF8.GetString(Convert.FromBase64String(s));
            return FromJson(json, now);
        }
    }
}
