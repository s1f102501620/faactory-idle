// 深海ランタン — ゲームの計算（ブラウザ版の GC をそのまま移したもの）
using System;
using System.Collections.Generic;
using System.Linq;
using static DeepSeaLantern.Core.GameData;

namespace DeepSeaLantern.Core
{
    public class GoldResult
    {
        public string k, n;
        public double amt, d;
    }

    public class OfflineResult
    {
        public double g, s;
        public bool capped;
    }

    public static class GameCore
    {
        // ---------- helpers ----------
        public static long Tot(long[] a) { long s = 0; for (int i = 0; i < a.Length; i++) s += a[i]; return s; }
        public static double PearlEff(double n) { return n <= 60 ? n : 60 * Math.Pow(n / 60, 0.45); }
        public static double Depth(double L) { return Math.Min(10994, 10994 * Math.Pow(Math.Log10(1 + L) / 21, 1.7)); }
        public static string Zone(double L)
        {
            double d = Depth(L); string z = ZONE_N[0];
            for (int i = 0; i < ZONE_D.Length; i++) if (d >= ZONE_D[i]) z = ZONE_N[i];
            return z;
        }
        public static int ZoneIndex(double L)
        {
            double d = Depth(L); int z = 0;
            for (int i = 0; i < ZONE_D.Length; i++) if (d >= ZONE_D[i]) z = i;
            return z;
        }
        public static int LocalHour(double nowMs)
        {
            return DateTimeOffset.FromUnixTimeMilliseconds((long)nowMs).ToLocalTime().Hour;
        }
        static double Cbrt(double x) { return x < 0 ? -Math.Pow(-x, 1.0 / 3) : Math.Pow(x, 1.0 / 3); }

        public static GameState NewState(double now)
        {
            var S = new GameState
            {
                own = new long[P.Count], pl = new double[P.Count], pmax = new long[P.Count],
                t0 = now, tRun = now, last = now, nextGold = now + 45000
            };
            return S;
        }

        public static GameState FixState(GameState S, double now)
        {
            if (S.own == null) S.own = new long[0];
            if (S.own.Length < P.Count) { var a = new long[P.Count]; Array.Copy(S.own, a, S.own.Length); S.own = a; }
            if (S.pl == null || S.pl.Length < P.Count) { var a = new double[P.Count]; if (S.pl != null) Array.Copy(S.pl, a, S.pl.Length); S.pl = a; }
            if (S.pmax == null || S.pmax.Length < P.Count) { var a = new long[P.Count]; if (S.pmax != null) Array.Copy(S.pmax, a, S.pmax.Length); S.pmax = a; }
            for (int q = 0; q < P.Count; q++) if (S.own[q] > S.pmax[q]) S.pmax[q] = S.own[q];
            if (S.fx == null) S.fx = new Effects();
            if (S.auto == null) S.auto = new AutoBuy();
            if (S.set == null) S.set = new Settings();
            if (S.ch == null) S.ch = "";
            if (S.dlog == null) S.dlog = new List<DiveLog>();
            if (S.t0 == 0) S.t0 = now;
            if (S.tRun == 0) S.tRun = now;
            Rogue.Fix(S, now);
            return S;
        }

        // ---------- derived values ----------
        public static Derived Recalc(GameState S)
        {
            int nsw = 0; var cd = S.chDone; string ch = S.ch ?? "";
            var pm = new double[P.Count]; for (int i = 0; i < pm.Length; i++) pm[i] = 1;
            double nocAdd = 0, cm = 1, cp = 0, gm = 1, gf = 1, gd = 1, gp = 1, ab = 1;
            var syn = new List<UpEffect>();
            foreach (var id in S.ups)
            {
                Upgrade u; if (!UI.TryGetValue(id, out u)) continue;
                var e = u.e;
                switch (e.t)
                {
                    case "prod": pm[e.i] *= e.m; break;
                    case "noc2": pm[0] *= 2; cm *= 2; break;
                    case "nocAdd": nocAdd += e.v; break;
                    case "click": cm *= e.m; break;
                    case "clickPct": cp += e.v; break;
                    case "global": nsw++; break;
                    case "syn": syn.Add(e); break;
                    case "gf": gf *= e.m; break;
                    case "gd": gd *= e.m; break;
                    case "gp": gp *= e.m; break;
                    case "ach": ab += e.v; break;
                }
            }
            var tr = S.tree;
            if (tr.Contains("t1")) cm *= 3;
            if (tr.Contains("t3")) gf *= 1.4;
            if (tr.Contains("t7")) gd *= 1.5;
            if (tr.Contains("t10")) ab *= 2;
            var cs = S.cons; double sE = S.sE;
            if (cs.Contains("c3")) gf *= 1.5;
            if (cs.Contains("c8")) ab *= 2;
            double swv = 0.25 + (tr.Contains("t16") ? 0.1 : 0) + (cd.Contains("k4") ? 0.1 : 0) + (cs.Contains("c7") ? 0.15 : 0);
            gm *= Math.Pow(1 + swv, nsw);
            if (tr.Contains("t13")) gm *= 2;
            if (tr.Contains("t14")) gm *= 2;
            if (tr.Contains("t18")) gm *= 3;
            if (tr.Contains("t20")) gm *= 3;
            if (tr.Contains("t22")) gm *= 5;
            if (cd.Contains("k2")) gm *= 2;
            if (tr.Contains("t15")) { gf *= 1.25; gp *= 3; }
            if (cd.Contains("k5")) ab *= 1.5;
            // 遺物（この潜航だけの力）
            var rm = Rogue.Mods(S);
            for (int i = 0; i < pm.Length && i < rm.sp.Length; i++) pm[i] *= rm.sp[i];
            cm *= rm.clickM; cp += rm.cp; gf *= rm.goldM;
            if (rm.curse) { cm = 0; cp = 0; }
            if (ch == "k2") { cm = 0; cp = 0; }
            foreach (var s in syn)
            {
                pm[s.a] *= 1 + 0.02 * S.own[s.b];
                pm[s.b] *= 1 + 0.003 * S.own[s.a];
            }
            long total = Tot(S.own), other = total - S.own[0];
            int nA = S.ach.Count;
            double achM = ch == "k5" ? 1 : 1 + 0.01 * nA * ab;
            double pe = (tr.Contains("t8") ? 0.06 : 0.04) + (tr.Contains("t19") ? 0.02 : 0) + (cd.Contains("k3") ? 0.02 : 0);
            double pearlM = ch == "k3" ? 1 : 1 + pe * PearlEff(S.pE);
            double sandM = (1 + 0.1 * SandEff(sE)) * (cs.Contains("c5") ? 3 : 1) * Math.Pow(1.25, S.lh);
            double G = gm * achM * pearlM * sandM * rm.lpsM;
            var each = new double[P.Count]; var contrib = new double[P.Count]; double lps = 0;
            for (int i = 0; i < P.Count; i++)
            {
                each[i] = (P[i].p + (i == 0 ? nocAdd * other : 0)) * pm[i] * G;
                contrib[i] = each[i] * S.own[i];
                lps += contrib[i];
            }
            return new Derived
            {
                pm = pm, each = each, contrib = contrib, lps = lps, cm = cm, cp = cp, G = G, gm = gm, achM = achM, pearlM = pearlM,
                pe = pe, ab = ab, gf = gf, gd = gd, gp = gp, total = total, nA = nA, swv = swv, ch = ch, sandM = sandM,
                costM = (tr.Contains("t5") ? 0.9 : 1) * (tr.Contains("t21") ? 0.85 : 1) * (cd.Contains("k1") ? 0.9 : 1) * rm.costM,
                rm = rm,
                upM = tr.Contains("t12") ? 0.75 : 1,
                R = ch == "k6" ? 1.22 : cd.Contains("k6") ? 1.14 : GameData.R,
                cap = ch == "k1" ? 10 : double.PositiveInfinity,
                offEff = tr.Contains("t2") || cs.Contains("c4") ? 1 : 0.5,
                offCap = (cs.Contains("c4") ? 48 : tr.Contains("t17") ? 24 : tr.Contains("t2") ? 12 : 4) * 3600
            };
        }

        public static double Frenzy(GameState S, double now) { return now < S.fx.f ? S.fx.fm : 1; }
        public static double LpsNow(GameState S, Derived D, double now) { return D.lps * Frenzy(S, now) * Rogue.LpsMul(S, D, now); }
        public static double ClickVal(GameState S, Derived D, double now)
        {
            double v = D.cm * D.G * Rogue.ClickMul(S, now) + D.cp * LpsNow(S, D, now);
            if (now < S.fx.c) v *= 77;
            return v;
        }

        // ---------- economy ----------
        public static double CostP(GameState S, Derived D, int i, long k)
        {
            double r = D.R, b = P[i].c * D.costM * Math.Pow(r, S.own[i]);
            return Math.Ceiling(b * (Math.Pow(r, k) - 1) / (r - 1));
        }
        public static long MaxP(GameState S, Derived D, int i)
        {
            double r = D.R, b = P[i].c * D.costM * Math.Pow(r, S.own[i]);
            double kd = Math.Floor(Math.Log(S.lux * (r - 1) / b + 1) / Math.Log(r));
            kd = Math.Min(kd, D.cap - S.own[i]);
            if (double.IsNaN(kd) || kd < 0) return 0;
            if (kd > 1e9) kd = 1e9;
            long k = (long)kd;
            while (k > 0 && CostP(S, D, i, k) > S.lux) k--;
            return Math.Max(0, k);
        }
        public static bool Capped(GameState S, Derived D, int i) { return S.own[i] >= D.cap; }
        public static bool BuyP(GameState S, Derived D, int i, long k)
        {
            if (k <= 0 || S.own[i] + k > D.cap) return false;
            double c = CostP(S, D, i, k);
            if (c > S.lux) return false;
            S.lux -= c; S.own[i] += k; if (k > S.maxBuy) S.maxBuy = k;
            if (S.own[i] > S.pmax[i]) S.pmax[i] = S.own[i];
            return true;
        }
        public static double CostU(GameState S, Derived D, Upgrade u) { return u.c * D.upM; }
        public static List<Upgrade> AvailU(GameState S)
        {
            if (S.ch == "k4") return new List<Upgrade>();
            return U.Where(u => !S.ups.Contains(u.id) && u.need(S)).ToList();
        }
        public static bool BuyU(GameState S, Derived D, string id)
        {
            Upgrade u; if (!UI.TryGetValue(id, out u) || S.ups.Contains(id)) return false;
            double c = CostU(S, D, u);
            if (c > S.lux || !u.need(S) || S.ch == "k4") return false;
            S.lux -= c; S.ups.Add(id); return true;
        }
        public static double Tick(GameState S, Derived D, double dt, double now)
        {
            double g = LpsNow(S, D, now) * dt, fz = Frenzy(S, now) * Rogue.LpsMul(S, D, now) * dt;
            S.lux += g; S.run += g; S.life += g; S.play += dt;
            for (int i = 0; i < P.Count; i++) S.pl[i] += D.contrib[i] * fz;
            if (D.lps > S.maxLps) S.maxLps = D.lps;
            return g;
        }
        public static double Click(GameState S, Derived D, double now)
        {
            double v = ClickVal(S, D, now);
            S.lux += v; S.run += v; S.life += v; S.clicks++; S.runClicks++; S.clickLux += v;
            return v;
        }
        public static List<Achievement> CheckAch(GameState S, Derived D, double now)
        {
            var got = new List<Achievement>();
            foreach (var a in A)
                if (!S.ach.Contains(a.id) && a.f(S, D, now)) { S.ach.Add(a.id); got.Add(a); }
            return got;
        }

        // ---------- pearls & diving ----------
        public static double SandEff(double n) { return n <= 20 ? n : 20 * Math.Pow(n / 20, 0.35); }
        public static double PearlMul(GameState S)
        {
            return (S.tree.Contains("t11") ? 1.25 : 1) * (1 + 0.05 * SandEff(S.sE)) * (S.cons.Contains("c2") ? 2 : 1);
        }
        public static double PearlsAt(GameState S) { return Math.Floor(3 * Cbrt(S.life / 1e6) * PearlMul(S)); }
        public static double PearlGain(GameState S) { return Math.Max(0, PearlsAt(S) - S.pE); }
        public static double NextPearlAt(GameState S)
        {
            double m = PearlMul(S), n = PearlsAt(S) + 1;
            return 1e6 * Math.Pow(n / m / 3, 3);
        }
        public static double Dive(GameState S, double now)
        {
            double g = PearlGain(S);
            S.dlog.Add(new DiveLog { n = S.dives + 1, sec = Math.Round((now - S.tRun) / 1000), g = g, run = S.run, ch = S.ch ?? "" });
            while (S.dlog.Count > 8) S.dlog.RemoveAt(0);
            S.pE += g; S.dives++;
            if (S.run > S.bestRun) S.bestRun = S.run;
            S.lux = 0; S.run = 0; S.runClicks = 0;
            S.own = new long[P.Count];
            S.ups.Clear(); S.fx = new Effects(); S.tRun = now;
            if (S.tree.Contains("t4")) { S.own[0] = 10; S.own[1] = 5; S.own[2] = 1; }
            S.nextGold = now + 30000; S.ch = "";
            S.req = null; S.reqNext = now + 60000;
            Rogue.ResetRun(S, now);
            return g;
        }

        // ---------- requests ----------
        public static bool ReqOpen(GameState S) { return S.dives >= 1; }
        public static Request NewReq(GameState S, Derived D, double now, Func<double> rnd)
        {
            int hi = 0;
            for (int i = 0; i < P.Count; i++) if (S.own[i] > 0) hi = i;
            var kinds = new List<string> { "own", "own", "click", "lux" };
            if (S.ch != "k5") kinds.Add("fish");
            if (S.ch != "k2") kinds.Add("click");
            else kinds = kinds.Where(k => k != "click").ToList();
            if (S.ch != "k4" && U.Count - S.ups.Count >= 6) kinds.Add("ups");
            if (!(D.lps > 0)) kinds = new List<string> { "own" };
            string kk = kinds[(int)Math.Floor(rnd() * kinds.Count)];
            var r = new Request { k = kk, t0 = now };
            if (kk == "own")
            {
                int j = Math.Max(0, hi - (rnd() < 0.4 || S.own[hi] < 5 ? 1 : 0));
                double cap = D.cap, have = S.own[j];
                r.i = j; r.goal = Math.Min(cap, have + Math.Max(3, Math.Ceiling(have * 0.2)));
                if (r.goal <= have) r = new Request { k = "lux", t0 = now, @base = S.run, goal = Math.Max(100, D.lps * 240) };
            }
            else if (kk == "click") { r.@base = S.clicks; r.goal = 50 + Math.Floor(rnd() * 4) * 20; }
            else if (kk == "fish") { r.@base = S.gold; r.goal = 1; }
            else if (kk == "lux") { r.@base = S.run; r.goal = Math.Max(100, D.lps * 240); }
            else { r.@base = S.ups.Count; r.goal = 3; }
            return r;
        }
        public static double ReqCur(GameState S, Request r)
        {
            if (r.k == "own") return S.own[r.i];
            return r.k == "click" ? S.clicks - r.@base : r.k == "fish" ? S.gold - r.@base : r.k == "lux" ? S.run - r.@base : S.ups.Count - r.@base;
        }
        public static double ReqProg(GameState S, Request r)
        {
            if (r.k == "own") return Math.Min(1, S.own[r.i] / r.goal);
            return Math.Max(0, Math.Min(1, ReqCur(S, r) / r.goal));
        }
        public static double ReqPay(GameState S, Derived D)
        {
            double g = Math.Max(50, D.lps * REQ_PAY) * (S.cons.Contains("c3") ? 2 : 1);
            S.lux += g; S.run += g; S.life += g; S.reqN++;
            return g;
        }

        // ---------- the return current ----------
        public static bool RetOpen(GameState S) { return S.end > 0; }
        public static double SandAt(GameState S) { return S.life >= 1e21 ? Math.Floor(10 * (1 + Math.Log10(S.life / 1e21))) : 0; }
        public static double NextSandAt(GameState S) { return 1e21 * Math.Pow(10, (SandAt(S) + 1) / 10 - 1); }
        public static double SandAvail(GameState S) { return S.sE - S.sS; }
        public static bool BuyK(GameState S, string id)
        {
            Constellation k; if (!KI.TryGetValue(id, out k) || S.cons.Contains(id) || SandAvail(S) < k.c) return false;
            S.cons.Add(id); S.sS += k.c; return true;
        }
        public static double LhCost(int l) { return Math.Ceiling(20 * Math.Pow(1.6, l)); }
        public static bool BuyLh(GameState S)
        {
            double c = LhCost(S.lh); if (SandAvail(S) < c) return false;
            S.lh++; S.sS += c; return true;
        }
        public static bool HasAuto(GameState S, string w)
        {
            return w == "u" ? (S.tree.Contains("t6") || S.cons.Contains("c6")) : (S.tree.Contains("t9") || S.cons.Contains("c6"));
        }
        public static double DoReturn(GameState S, double now)
        {
            double g = SandAt(S); if (g <= 0) return 0;
            S.sE += g; S.loops++;
            if (S.run > S.bestRun) S.bestRun = S.run;
            S.lux = 0; S.run = 0; S.life = 0; S.runClicks = 0; S.pE = 0; S.pS = 0;
            if (!S.cons.Contains("c1")) S.tree.Clear();
            S.own = new long[P.Count];
            S.ups.Clear(); S.fx = new Effects(); S.tRun = now; S.ch = ""; S.lb = 0;
            if (S.tree.Contains("t4")) { S.own[0] = 10; S.own[1] = 5; S.own[2] = 1; }
            S.nextGold = now + 30000; S.req = null; S.reqNext = now + 60000;
            Rogue.ResetRun(S, now);
            return g;
        }

        // ---------- trials ----------
        public static bool ChOpen(GameState S) { return S.dives >= CH_UNLOCK; }
        public static double StartCh(GameState S, string id, double now) { double g = Dive(S, now); S.ch = id; return g; }
        public static Trial CheckCh(GameState S)
        {
            Trial c; if (string.IsNullOrEmpty(S.ch) || !CI.TryGetValue(S.ch, out c)) return null;
            if (S.run >= c.g) { S.chDone.Add(c.id); S.ch = ""; return c; }
            return null;
        }
        public static double TreeAvail(GameState S) { return S.pE - S.pS; }
        public static bool BuyT(GameState S, string id)
        {
            foreach (var t in T)
            {
                if (t.id != id) { if (!S.tree.Contains(t.id)) return false; continue; }
                if (S.tree.Contains(id) || TreeAvail(S) < t.c) return false;
                S.tree.Add(id); S.pS += t.c; return true;
            }
            return false;
        }

        // ---------- golden fish ----------
        public static double GoldDelay(Derived D, double rnd) { return (80 + rnd * 120) * 1000 / D.gf; }
        public static GoldResult RainbowHit(GameState S, Derived D, double now)
        {
            S.gold++; S.rb++;
            double l = D.lps, amt = Math.Max(l * 180, Math.Min(S.lux * 0.3, l * 2700)) * D.gp + 77;
            S.lux += amt; S.run += amt; S.life += amt;
            S.fx.f = now + 30000 * D.gd; S.fx.fm = 7;
            return new GoldResult { k = "rainbow", n = "虹の光魚", amt = amt, d = 30 * D.gd };
        }
        public static GoldResult GoldHit(GameState S, Derived D, double now, double rnd)
        {
            S.gold++;
            double gd = D.gd;
            if (rnd < 0.5)
            {
                double l = D.lps;
                double amt = Math.Max(l * 60, Math.Min(S.lux * 0.15, l * 900)) * D.gp + 13;
                S.lux += amt; S.run += amt; S.life += amt;
                return new GoldResult { k = "lucky", n = "豊漁", amt = amt };
            }
            else if (rnd < 0.88)
            {
                S.fx.f = now + 30000 * gd; S.fx.fm = 7;
                return new GoldResult { k = "frenzy", n = "光の奔流", d = 30 * gd };
            }
            S.fx.c = now + 13000 * gd;
            return new GoldResult { k = "click", n = "閃光の指先", d = 13 * gd };
        }

        // ---------- offline ----------
        public static OfflineResult Offline(GameState S, Derived D, double sec)
        {
            double s = Math.Min(sec, D.offCap);
            double g = D.lps * s * D.offEff;
            S.lux += g; S.run += g; S.life += g;
            return new OfflineResult { g = g, s = s, capped = sec > D.offCap };
        }

        public static string UDesc(Upgrade u, Func<double, bool, string> F)
        {
            var e = u.e;
            switch (e.t)
            {
                case "prod": return P[e.i].n + "の光 ×2";
                case "noc2": return "夜光虫の光とクリックの光 ×2";
                case "nocAdd": return "夜光虫1匹ごとに、ほかの生物1体あたり +" + F(e.v, true) + " 光/秒";
                case "click": return "クリックの光 ×" + e.m;
                case "clickPct": return "クリックするたび、光/秒の1%を追加で得る";
                case "global": return "すべての光 +25%（深淵の記憶と試練で強まる）";
                case "syn": return P[e.a].n + "は" + P[e.b].n + "1" + P[e.b].u + "ごとに+2%、" + P[e.b].n + "は" + P[e.a].n + "1" + P[e.a].u + "ごとに+0.3%";
                case "ach": return "実績1つあたりのボーナス +0.5%";
                case "gf": return "幻の光魚が現れやすくなる（×1.25）";
                case "gd": return "光魚の効果時間 ×1.5";
                case "gp": return "「豊漁」で得る光 ×2";
            }
            return "";
        }
    }
}
