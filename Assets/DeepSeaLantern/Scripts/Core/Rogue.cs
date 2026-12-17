// 深海ランタン — 「ドパ」要素（コンボ・会心・フィーバー・レア個体・遺物ドラフト・臨時イベント）
// UnityEngine に依存しない純粋な C#。乱数は呼び出し側から渡すので、テストで結果を固定できる。
using System;
using System.Collections.Generic;
using System.Linq;

namespace DeepSeaLantern.Core
{
    /// <summary>ドパ要素の状態（GameState.rg）。遺物とドラフトは潜航ごとに消え、図鑑と記録は残る</summary>
    public class RogueState
    {
        // フィーバー「深海の大発光」
        public double fv;          // ゲージ 0..1
        public double fvEnd;       // 終わる時刻（ms）
        public double fvPow = 5;   // いまのフィーバーの倍率
        public int fvN;            // これまでの回数
        // コンボ・会心
        public int combo, comboMax;
        public double comboT;      // 最後にランタンに触れた時刻（ms）
        public long crits;
        // 遺物（この潜航だけ）
        public Dictionary<string, int> rel = new Dictionary<string, int>();
        public int dr;                                   // この潜航で受け取ったドラフトの数
        public List<string> offer = new List<string>();  // 選ぶのを待っている3択（空なら無し）
        public int rerolls;                              // この3択で使った引き直し
        public HashSet<string> seen = new HashSet<string>(); // 遺物図鑑（ずっと残る）
        // レア個体
        public double rareNext;
        public int[] rareN = new int[4];
        // 臨時イベント
        public double evNext, rushEnd;
        public int evN;
    }

    public class Relic
    {
        public string id, n, d, g;  // g = 一文字の印
        public int r, max = 1;      // r = 0 コモン / 1 レア / 2 激レア / 3 伝説
        public int sp = -1;         // 生き物の加護なら生き物の番号
    }

    /// <summary>遺物から求める倍率（Recalc で使う）</summary>
    public class RogueMods
    {
        public double[] sp = new double[12];
        public double lpsM = 1, clickM = 1, cp, costM = 1, goldM = 1;
        public double critC, critM = 1, comboCap, feverGainM = 1, feverDurM = 1, feverPowAdd, rareM = 1, bountyM = 1;
        public bool curse, chain, idle, heart;
    }

    public class ClickHit
    {
        public double v;
        public bool crit, feverStart;
        public int combo, milestone; // milestone > 0 ならその節目（25, 50, 100 …）に届いた
    }

    public class RareHitResult
    {
        public int tier;
        public double amt;
        public bool feverStart;
    }

    public static class Rogue
    {
        public const double COMBO_GAP = 1200;     // この時間（ms）のうちに次を押せばコンボが続く
        public const double COMBO_BASE_CAP = 100;
        public const double CRIT_BASE = 0.04, CRIT_MUL = 10;
        public const double FEVER_MS = 20000, FEVER_POW = 5;
        public const double GAUGE_CLICK = 0.012, GAUGE_CRIT = 0.03, GAUGE_SEC = 1.0 / 300;
        public static readonly string[] TIER_N = { "コモン", "レア", "激レア", "幻" };
        public static readonly string[] TIER_COL = { "#9ff7e8", "#7fb6ff", "#d49bff", "#ffd36b" };
        static readonly double[] TIER_W = { 62, 27, 9, 2 };
        static readonly double[] TIER_SEC = { 20, 60, 240, 900 };
        static readonly double[] TIER_GAUGE = { .08, .15, .3, .6 };
        public static readonly string[] RAR_N = { "コモン", "レア", "激レア", "伝説" };
        public static readonly string[] RAR_COL = { "#bfe9f0", "#7fb6ff", "#d49bff", "#ffd36b" };
        static readonly double[] RAR_W = { 60, 27, 10, 3 };

        /// <summary>この潜航で集めた光（S.run）がここに届くたびに、遺物の3択が出る</summary>
        public static readonly double[] DRAFT_AT = { 300, 3e4, 3e6, 3e8, 3e10, 3e13, 3e16, 3e19, 3e22, 3e25 };

        public static readonly List<Relic> R = new List<Relic>();
        public static readonly Dictionary<string, Relic> RI = new Dictionary<string, Relic>();

        static Rogue()
        {
            Action<Relic> add = x => { R.Add(x); RI[x.id] = x; };
            // コモン
            add(new Relic { id = "glow", n = "夜光の欠片", d = "すべての光 +30%", g = "光", r = 0, max = 5 });
            add(new Relic { id = "tap", n = "海鳴りの指輪", d = "クリックの光 ×3", g = "指", r = 0, max = 3 });
            add(new Relic { id = "combo", n = "潮の拍子木", d = "コンボの上限 +100（倍率がさらに伸びる）", g = "拍", r = 0, max = 3 });
            add(new Relic { id = "crit", n = "砕けた貝殻", d = "会心の確率 +6%", g = "貝", r = 0, max = 4 });
            add(new Relic { id = "fvg", n = "満ち潮の鈴", d = "大発光のゲージがたまる速さ ×1.5", g = "鈴", r = 0, max = 3 });
            add(new Relic { id = "cheap", n = "古い網", d = "生き物の値段 −10%", g = "網", r = 0, max = 3 });
            add(new Relic { id = "fish", n = "光魚の鱗", d = "幻の光魚が現れやすくなる ×1.4", g = "鱗", r = 0, max = 3 });
            for (int i = 0; i < 12; i++)
                add(new Relic { id = "sp" + i, n = GameData.P[i].n + "の加護", d = GameData.P[i].n + "の光 ×4", g = "護", r = 0, max = 3, sp = i });
            // レア
            add(new Relic { id = "critd", n = "鯨の牙", d = "会心の倍率 ×2", g = "牙", r = 1, max = 2 });
            add(new Relic { id = "fvd", n = "長い夜", d = "大発光の時間 +50%", g = "夜", r = 1, max = 2 });
            add(new Relic { id = "rare", n = "星読みの羅針盤", d = "レア個体が現れやすくなる ×2", g = "羅", r = 1, max = 2 });
            add(new Relic { id = "bounty", n = "黄金の釣り針", d = "レア個体の光 ×2.5", g = "針", r = 1, max = 2 });
            add(new Relic { id = "echo", n = "残響の巻貝", d = "クリックするたび、光/秒の3%を追加で得る", g = "響", r = 1, max = 3 });
            add(new Relic { id = "swarm", n = "群れの旗", d = "迎えた生き物の種類1つごとに、すべての光 +12%", g = "旗", r = 1, max = 2 });
            // 激レア
            add(new Relic { id = "fvp", n = "大潮の冠", d = "大発光の倍率 +3（×5 → ×8）", g = "冠", r = 2, max = 2 });
            add(new Relic { id = "chain", n = "連鎖の珊瑚", d = "会心が出るとコンボ +10、ゲージ +3%", g = "連", r = 2 });
            add(new Relic { id = "idle", n = "静寂の灯", d = "5秒触れずにいると、光/秒 ×2", g = "静", r = 2 });
            // 伝説
            add(new Relic { id = "curse", n = "呪われた灯", d = "すべての光 ×4。ただしクリックの光は 0", g = "呪", r = 3 });
            add(new Relic { id = "dice", n = "運命の骰子", d = "会心の確率 +25%、会心の倍率 ×1.5", g = "骰", r = 3 });
            add(new Relic { id = "heart", n = "深淵の心臓", d = "大発光のあいだ、すべての光がさらに ×2、レア個体が次々に現れる", g = "心", r = 3 });
        }

        public static int Lv(GameState S, string id) { int n; return S.rg.rel.TryGetValue(id, out n) ? n : 0; }

        // ---------- mods ----------
        public static RogueMods Mods(GameState S)
        {
            var m = new RogueMods();
            for (int i = 0; i < m.sp.Length; i++) m.sp[i] = Math.Pow(4, Lv(S, "sp" + i));
            m.lpsM = 1 + 0.3 * Lv(S, "glow");
            m.clickM = Math.Pow(3, Lv(S, "tap"));
            m.comboCap = COMBO_BASE_CAP + 100 * Lv(S, "combo");
            m.critC = 0.06 * Lv(S, "crit");
            m.feverGainM = Math.Pow(1.5, Lv(S, "fvg"));
            m.costM = Math.Pow(0.9, Lv(S, "cheap"));
            m.goldM = Math.Pow(1.4, Lv(S, "fish"));
            m.critM = Math.Pow(2, Lv(S, "critd"));
            m.feverDurM = 1 + 0.5 * Lv(S, "fvd");
            m.rareM = Math.Pow(2, Lv(S, "rare"));
            m.bountyM = Math.Pow(2.5, Lv(S, "bounty"));
            m.cp = 0.03 * Lv(S, "echo");
            if (Lv(S, "swarm") > 0)
            {
                int kinds = 0; for (int i = 0; i < S.own.Length; i++) if (S.own[i] > 0) kinds++;
                m.lpsM *= 1 + 0.12 * kinds * Lv(S, "swarm");
            }
            m.feverPowAdd = 3 * Lv(S, "fvp");
            m.chain = Lv(S, "chain") > 0;
            m.idle = Lv(S, "idle") > 0;
            if (Lv(S, "curse") > 0) { m.curse = true; m.lpsM *= 4; }
            if (Lv(S, "dice") > 0) { m.critC += 0.25; m.critM *= 1.5; }
            m.heart = Lv(S, "heart") > 0;
            return m;
        }

        // ---------- fever ----------
        public static bool InFever(GameState S, double now) { return now < S.rg.fvEnd; }
        public static double FeverLeft(GameState S, double now) { return Math.Max(0, (S.rg.fvEnd - now) / 1000); }
        /// <summary>光/秒にかかる倍率（大発光・静寂の灯）。光の奔流（×7）とは別に掛け合わさる</summary>
        public static double LpsMul(GameState S, Derived D, double now)
        {
            double m = 1;
            if (InFever(S, now)) m *= S.rg.fvPow * (D.rm != null && D.rm.heart ? 2 : 1);
            if (D.rm != null && D.rm.idle && S.rg.comboT > 0 && now - S.rg.comboT >= 5000) m *= 2;
            return m;
        }
        public static double ClickMul(GameState S, double now) { return InFever(S, now) ? S.rg.fvPow : 1; }

        public static bool StartFever(GameState S, Derived D, double now, double sec = 0)
        {
            var g = S.rg; var rm = D.rm ?? new RogueMods();
            double dur = (sec > 0 ? sec * 1000 : FEVER_MS) * rm.feverDurM;
            g.fvPow = FEVER_POW + rm.feverPowAdd;
            g.fvEnd = Math.Max(g.fvEnd, now) + dur;
            g.fv = 0; g.fvN++;
            return true;
        }
        /// <summary>ゲージを足す。満タンになったら大発光を始めて true を返す（大発光中はたまらない）</summary>
        public static bool AddGauge(GameState S, Derived D, double amount, double now)
        {
            if (InFever(S, now) || amount <= 0) return false;
            var rm = D.rm ?? new RogueMods();
            S.rg.fv = Math.Min(1, S.rg.fv + amount * rm.feverGainM);
            if (S.rg.fv >= 1) { StartFever(S, D, now); return true; }
            return false;
        }

        // ---------- click ----------
        public static double ComboMul(GameState S, Derived D)
        {
            double cap = D.rm != null ? D.rm.comboCap : COMBO_BASE_CAP;
            return 1 + 2 * Math.Min(S.rg.combo, cap) / 100.0;
        }
        public static double CritChance(GameState S, Derived D, double now)
        {
            double c = CRIT_BASE + (D.rm != null ? D.rm.critC : 0) + (InFever(S, now) ? 0.2 : 0);
            return Math.Min(0.9, c);
        }
        public static double CritMul(Derived D) { return CRIT_MUL * (D.rm != null ? D.rm.critM : 1); }
        static readonly int[] MILESTONES = { 25, 50, 100, 200, 300, 500, 1000 };

        /// <summary>ランタンに触れる。コンボ・会心・ゲージを進めて、得た光を返す</summary>
        public static ClickHit Click(GameState S, Derived D, double now, double rnd)
        {
            var g = S.rg; var hit = new ClickHit();
            int prev = g.comboT > 0 && now - g.comboT <= COMBO_GAP ? g.combo : 0;
            g.combo = g.comboT > 0 && now - g.comboT <= COMBO_GAP ? g.combo + 1 : 1;
            g.comboT = now;
            hit.crit = rnd < CritChance(S, D, now);
            if (hit.crit) { g.crits++; if (D.rm != null && D.rm.chain) g.combo += 10; }
            if (g.combo > g.comboMax) g.comboMax = g.combo;
            double v = GameCore.ClickVal(S, D, now) * ComboMul(S, D) * (hit.crit ? CritMul(D) : 1);
            S.lux += v; S.run += v; S.life += v; S.clicks++; S.runClicks++; S.clickLux += v;
            hit.v = v; hit.combo = g.combo;
            foreach (var m in MILESTONES) if (prev < m && g.combo >= m) hit.milestone = m;
            double gain = GAUGE_CLICK + (hit.crit ? GAUGE_CRIT + (D.rm != null && D.rm.chain ? 0.03 : 0) : 0);
            hit.feverStart = AddGauge(S, D, gain, now);
            return hit;
        }

        /// <summary>時間でもゲージが少しずつたまる（放置派も大発光に出会える）。0.1 秒ごとに呼ぶ</summary>
        public static bool Passive(GameState S, Derived D, double dt, double now)
        {
            if (dt <= 0 || dt > 5 || !(D.lps > 0)) return false;
            return AddGauge(S, D, GAUGE_SEC * dt, now);
        }

        // ---------- rare creatures ----------
        public static double RareDelay(GameState S, Derived D, double now, double rnd)
        {
            double m = D.rm != null ? D.rm.rareM : 1;
            if (InFever(S, now)) m *= D.rm != null && D.rm.heart ? 6 : 3;
            if (now < S.rg.rushEnd) m *= 8;
            return (50 + rnd * 60) * 1000 / m;
        }
        public static int RollTier(double rnd)
        {
            double sum = TIER_W.Sum(), x = rnd * sum;
            for (int t = 0; t < TIER_W.Length; t++) { if (x < TIER_W[t]) return t; x -= TIER_W[t]; }
            return 0;
        }
        public static RareHitResult RareHit(GameState S, Derived D, double now, int tier)
        {
            tier = Math.Max(0, Math.Min(3, tier));
            double l = D.lps, bm = D.rm != null ? D.rm.bountyM : 1;
            double amt = (Math.Max(50, l * TIER_SEC[tier]) + GameCore.ClickVal(S, D, now) * new[] { 10.0, 30, 100, 300 }[tier]) * bm;
            S.lux += amt; S.run += amt; S.life += amt;
            S.rg.rareN[tier]++;
            var r = new RareHitResult { tier = tier, amt = amt };
            if (tier == 3) { StartFever(S, D, now); r.feverStart = true; }
            else r.feverStart = AddGauge(S, D, TIER_GAUGE[tier], now);
            return r;
        }

        // ---------- relic draft ----------
        public static bool DraftDue(GameState S)
        {
            var g = S.rg;
            return g.offer.Count == 0 && g.dr < DRAFT_AT.Length && S.run >= DRAFT_AT[g.dr];
        }
        static bool Offerable(GameState S, Relic x)
        {
            if (Lv(S, x.id) >= x.max) return false;
            if (x.sp >= 0 && !(S.own[x.sp] > 0)) return false;
            if (x.id == "curse" && S.ch == "k2") return false; // クリックなしの試練では意味がない
            return true;
        }
        /// <summary>3択を作る。深いドラフトほど珍しい遺物が出やすい</summary>
        public static List<string> MakeOffer(GameState S, Func<double> rnd, int n = 3)
        {
            var pool = R.Where(x => Offerable(S, x)).ToList();
            var pick = new List<string>();
            int boost = S.rg.dr;
            for (int k = 0; k < n && pool.Count > 0; k++)
            {
                var w = new double[4];
                for (int t = 0; t < 4; t++) w[t] = RAR_W[t] * (t == 0 ? Math.Max(.4, 1 - .06 * boost) : 1 + .25 * boost * t);
                int rar = 0; double sum = 0; for (int t = 0; t < 4; t++) if (pool.Any(x => x.r == t)) sum += w[t];
                double v = rnd() * sum;
                for (int t = 0; t < 4; t++) { if (!pool.Any(x => x.r == t)) continue; if (v < w[t]) { rar = t; break; } v -= w[t]; rar = t; }
                var cand = pool.Where(x => x.r == rar).ToList();
                // 加護は 12 種あって出すぎるので、同じ重みの1枠にまとめる
                var sps = cand.Where(x => x.sp >= 0).ToList();
                var others = cand.Where(x => x.sp < 0).ToList();
                Relic c;
                if (sps.Count > 0 && (others.Count == 0 || rnd() < 1.0 / (others.Count + 1))) c = sps[(int)(rnd() * sps.Count) % sps.Count];
                else c = others[(int)(rnd() * others.Count) % others.Count];
                pick.Add(c.id); pool.Remove(c);
            }
            return pick;
        }
        public static void OpenDraft(GameState S, Func<double> rnd)
        {
            S.rg.offer = MakeOffer(S, rnd); S.rg.rerolls = 0;
            if (S.rg.offer.Count == 0) S.rg.dr++; // もう取れる遺物がない
        }
        public static bool Reroll(GameState S, Func<double> rnd)
        {
            if (S.rg.offer.Count == 0 || S.rg.rerolls >= 1) return false;
            S.rg.offer = MakeOffer(S, rnd); S.rg.rerolls++;
            return true;
        }
        public static Relic Take(GameState S, string id)
        {
            Relic x; if (!S.rg.offer.Contains(id) || !RI.TryGetValue(id, out x)) return null;
            int lv = Lv(S, id); S.rg.rel[id] = lv + 1;
            S.rg.seen.Add(id); S.rg.offer.Clear(); S.rg.dr++;
            return x;
        }

        // ---------- random events ----------
        public static double EventDelay(double rnd) { return (240 + rnd * 300) * 1000; }
        /// <summary>臨時イベントの種類：tide（大潮＝小さな大発光）/ school（光魚）/ rush（レア個体が続々）/ meteor（流れ星の光）</summary>
        public static string RollEvent(GameState S, double rnd)
        {
            var k = new List<string> { "tide", "tide", "rush", "meteor" };
            if (S.ch != "k5") k.Add("school");
            return k[(int)(rnd * k.Count) % k.Count];
        }

        // ---------- dive ----------
        public static void ResetRun(GameState S, double now)
        {
            var g = S.rg;
            g.rel.Clear(); g.dr = 0; g.offer.Clear(); g.rerolls = 0;
            g.fv = 0; g.fvEnd = 0; g.combo = 0; g.rushEnd = 0;
            g.rareNext = now + 40000;
        }
        public static void Fix(GameState S, double now)
        {
            if (S.rg == null) S.rg = new RogueState();
            var g = S.rg;
            if (g.rel == null) g.rel = new Dictionary<string, int>();
            if (g.offer == null) g.offer = new List<string>();
            if (g.seen == null) g.seen = new HashSet<string>();
            if (g.rareN == null || g.rareN.Length < 4) { var a = new int[4]; if (g.rareN != null) Array.Copy(g.rareN, a, g.rareN.Length); g.rareN = a; }
            g.offer = g.offer.Where(RI.ContainsKey).ToList();
            foreach (var k in g.rel.Keys.Where(k => !RI.ContainsKey(k)).ToList()) g.rel.Remove(k);
            if (g.rareNext <= 0) g.rareNext = now + 40000;
            if (g.evNext <= 0) g.evNext = now + 180000;
        }

        // ---------- save ----------
        public static Dictionary<string, object> ToObj(RogueState g)
        {
            var rel = new Dictionary<string, object>(); foreach (var kv in g.rel) rel[kv.Key] = (double)kv.Value;
            var seen = new Dictionary<string, object>(); foreach (var k in g.seen) seen[k] = 1.0;
            return new Dictionary<string, object> {
                { "fv", g.fv }, { "fe", g.fvEnd }, { "fp", g.fvPow }, { "fn", (double)g.fvN },
                { "cm", (double)g.comboMax }, { "cr", (double)g.crits },
                { "rel", rel }, { "dr", (double)g.dr }, { "off", g.offer.Cast<object>().ToList() }, { "rr", (double)g.rerolls }, { "seen", seen },
                { "rn", g.rareN.Select(x => (object)(double)x).ToList() }, { "rx", g.rareNext },
                { "ev", g.evNext }, { "ru", g.rushEnd }, { "en", (double)g.evN }
            };
        }
        static double N(Dictionary<string, object> o, string k, double def = 0)
        {
            object v; if (!o.TryGetValue(k, out v) || v == null) return def;
            return v is double ? (double)v : v is bool ? ((bool)v ? 1 : 0) : def;
        }
        public static RogueState FromObj(object obj)
        {
            var g = new RogueState();
            var o = obj as Dictionary<string, object>; if (o == null) return g;
            g.fv = Math.Max(0, Math.Min(1, N(o, "fv"))); g.fvEnd = N(o, "fe"); g.fvPow = N(o, "fp", FEVER_POW); g.fvN = (int)N(o, "fn");
            g.comboMax = (int)N(o, "cm"); g.crits = (long)N(o, "cr");
            object v;
            if (o.TryGetValue("rel", out v) && v is Dictionary<string, object>)
                foreach (var kv in (Dictionary<string, object>)v) if (kv.Value is double && (double)kv.Value >= 1) g.rel[kv.Key] = (int)(double)kv.Value;
            g.dr = (int)N(o, "dr");
            if (o.TryGetValue("off", out v) && v is List<object>) g.offer = ((List<object>)v).OfType<string>().ToList();
            g.rerolls = (int)N(o, "rr");
            if (o.TryGetValue("seen", out v) && v is Dictionary<string, object>) foreach (var kv in (Dictionary<string, object>)v) g.seen.Add(kv.Key);
            if (o.TryGetValue("rn", out v) && v is List<object>) { var l = (List<object>)v; for (int i = 0; i < 4 && i < l.Count; i++) g.rareN[i] = l[i] is double ? (int)(double)l[i] : 0; }
            g.rareNext = N(o, "rx"); g.evNext = N(o, "ev"); g.rushEnd = N(o, "ru"); g.evN = (int)N(o, "en");
            return g;
        }
    }
}
