// 深海ランタン — ゲームデータ（生物・強化・記憶・試練・実績・星座）
using System;
using System.Collections.Generic;
using System.Linq;

namespace DeepSeaLantern.Core
{
    public class Producer
    {
        public string id, n, d, col, lore, u;
        public double c, p;
    }

    public class UpEffect
    {
        public string t;
        public int i, a, b;
        public double m, v;
    }

    public class Upgrade
    {
        public string id, n, k, hint;
        public double c;
        public int ic = -1;
        public UpEffect e;
        public Func<GameState, bool> need;
    }

    public class TreeNode { public string id, n, d; public double c; }
    public class Trial { public string id, n, d, r; public double g; }
    public class Constellation { public string id, n, d; public double c; }

    public class Achievement
    {
        public string id, n, d;
        public Func<GameState, Derived, double, bool> f;
    }

    public static class GameData
    {
        public const double R = 1.15;
        public static readonly List<Producer> P = new List<Producer>();
        public static readonly List<Upgrade> U = new List<Upgrade>();
        public static readonly Dictionary<string, Upgrade> UI = new Dictionary<string, Upgrade>();
        public static readonly List<TreeNode> T = new List<TreeNode>();
        public static readonly List<Trial> C = new List<Trial>();
        public static readonly Dictionary<string, Trial> CI = new Dictionary<string, Trial>();
        public static readonly List<Achievement> A = new List<Achievement>();
        public static readonly Dictionary<string, Achievement> AI = new Dictionary<string, Achievement>();
        public static readonly List<Constellation> K = new List<Constellation>();
        public static readonly Dictionary<string, Constellation> KI = new Dictionary<string, Constellation>();
        public const int CH_UNLOCK = 5;
        public const double REQ_GAP = 240000, REQ_PAY = 120;

        public static readonly string[] DIVE_LINES = {
            "水面の光が遠ざかる。手の中のランタンだけが、まだ温かい。", "潜るたびに、海は少しずつ色を変えていく。", "真珠の中には、前の潜航の光が眠っている。",
            "どこかで鯨の歌が聞こえた気がした。", "深さは怖くない。光があれば、どこまでも行ける。", "夜光虫たちは覚えている。前にもここで会ったことを。",
            "海の底から、ゆっくりとした鼓動が響いてくる。", "光は消えない。形を変えて、次の海へ渡っていく。", "誰かが昔、この海に灯台を建てた。何のために。",
            "下へ、下へ。上も下も、もうわからない。", "海の底に星がある。それを見た者は、まだいない。", "ランタンの光が、何かの瞳に映っている。"
        };

        public static readonly double[] ZONE_D = { 0, 200, 1000, 4000, 6000 };
        public static readonly string[] ZONE_N = { "表層", "薄明層", "漸深層", "深海層", "超深海層" };

        static GameData() { Build(); }

        static void Prod(string id, string n, string d, double c, double p, string col)
        {
            P.Add(new Producer { id = id, n = n, d = d, c = c, p = p, col = col });
        }

        static void Ach(string id, string n, string d, Func<GameState, Derived, double, bool> f)
        {
            A.Add(new Achievement { id = id, n = n, d = d, f = f });
        }

        static string Num(double v) { return "{" + v.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "}"; }

        static void Build()
        {
            Prod("noc", "夜光虫", "波間でまたたく小さな光。触れるたびに青く灯る。", 15, 0.1, "#7df9e4");
            Prod("ost", "ウミホタル", "青い光の粒を吐く小さな甲殻類。群れると海が星空になる。", 100, 1, "#5fb8ff");
            Prod("cte", "クシクラゲ", "虹色の櫛板を波打たせて泳ぐ。光を散らして増やす。", 1100, 8, "#c8a6ff");
            Prod("sqd", "ホタルイカ", "体中に発光器をもつ。春の群れは海面を青く染める。", 12000, 55, "#4f8dff");
            Prod("ang", "チョウチンアンコウ", "頭の提灯で闇を釣る。釣れるのは獲物か、光か。", 130000, 330, "#ffe28a");
            Prod("cor", "発光サンゴ礁", "海底に広がる光の森。眠らない街のように瞬き続ける。", 1.4e6, 1800, "#ff8fc8");
            Prod("ven", "熱水噴出孔", "地球の熱を光に変える煙突。まわりに不思議な生き物が集う。", 2e7, 11500, "#ff9a5a");
            Prod("rui", "沈んだ灯台", "いつかの文明が遺した灯り。誰もいない海底で今も回る。", 3.3e8, 85000, "#fff3c4");
            Prod("whl", "光鯨", "星を飲み込んだ鯨。その歌声は光の波になって広がる。", 5.1e9, 6e5, "#9ff0ff");
            Prod("hrt", "海溝の心臓", "最深部で脈打つ巨大な何か。鼓動のたびに海が明るむ。", 7.5e10, 3.9e6, "#ff6b7a");
            Prod("sky", "逆さ星の海淵", "海の底に星空がある。降り注ぐ光はどこから来るのか。", 1e12, 2.3e7, "#fff7a8");
            Prod("eye", "深淵の瞳", "こちらを見つめていたのは、光そのものだった。", 1.4e13, 1.4e8, "#b6fff0");

            string[] LORE = {
                "海面近くで波に揺られる、いちばん小さな灯り。ひとつひとつは弱くても、集まれば道しるべになる。",
                "驚くと青い光の粒を吐き出す。昔の人はこれを乾かして、夜の灯りにしたという。",
                "光を反射する八列の櫛板で、虹色の波を走らせる。自分では光らず、光を飾る名人。",
                "腕の先に三つの大きな発光器をもつ。春の夜、群れが浜に寄ると海岸線が青く縁どられる。",
                "頭から伸びた竿の先で光る疑似餌。暗闇では、光るものに近づくのがいちばん危ない。",
                "深い海でも育つ不思議なサンゴ。ゆっくり明滅するリズムは、まるで呼吸のよう。",
                "海底から熱水が噴き出す煙突。日の光を知らない生き物たちが、ここに町をつくる。",
                "いつ沈んだのか誰も知らない灯台。レンズは今もまわり、来るはずのない船を照らす。",
                "星をのみこんだという伝説の鯨。歌うたびに体の模様が光り、その声は何百キロも届く。",
                "海溝の底で脈打つ赤い塊。鼓動のたびに周りの水が温まり、光が少しだけ増える。",
                "見上げると、海の底に星空がある。降りそそぐ光の粒は、どこか遠い場所の星かもしれない。",
                "闇の向こうでゆっくりと瞬く巨大な瞳。光を集めてきたのは、あなたか、それとも。"
            };
            string[] UNIT = { "匹", "匹", "匹", "匹", "匹", "個", "基", "基", "頭", "個", "個", "個" };
            for (int i = 0; i < P.Count; i++) { P[i].lore = LORE[i]; P[i].u = UNIT[i]; }

            // ---------- upgrades ----------
            string[] TN = { "目覚め", "群れ", "共鳴", "満潮", "極光", "深化", "神話", "永劫", "彼方" };
            int[] TA = { 1, 5, 25, 50, 100, 150, 200, 250, 300 };
            double[] TC = { 10, 50, 500, 5e4, 5e6, 5e8, 5e10, 5e12, 5e14 };
            double[] NOC = { 0, 0, 0, 0.1, 0.5, 5, 50, 500, 5000 };
            for (int pi = 0; pi < P.Count; pi++)
            {
                var p = P[pi];
                for (int t = 0; t < TA.Length; t++)
                {
                    int i = pi, a = TA[t];
                    UpEffect e = i == 0 ? (t < 3 ? new UpEffect { t = "noc2" } : new UpEffect { t = "nocAdd", v = NOC[t] }) : new UpEffect { t = "prod", i = i, m = 2 };
                    U.Add(new Upgrade { id = "p" + i + "_" + t, n = p.n + "・" + TN[t], c = p.c * TC[t], k = "prod", ic = i, e = e, need = S => S.own[i] >= a, hint = p.n + "を" + a + p.u });
                }
            }
            object[][] CL = { new object[] { "c0", "共鳴する指先", 100.0, 2.0, 40.0 }, new object[] { "c1", "光る手袋", 700.0, 2.0, 300.0 }, new object[] { "c2", "潮の拍動", 1.5e4, 2.0, 4000.0 } };
            foreach (var x in CL)
            {
                double need = (double)x[4];
                U.Add(new Upgrade { id = (string)x[0], n = (string)x[1], c = (double)x[2], k = "click", e = new UpEffect { t = "click", m = (double)x[3] }, need = S => S.run >= need, hint = "光を" + need });
            }
            string[] CPN = { "深海の鼓動", "脈打つ指", "光の打鍵", "雷のひと触れ", "星を叩く", "神話の一撃", "永劫の指先" };
            for (int k = 0; k < CPN.Length; k++)
            {
                double c = 5e4 * Math.Pow(100, k);
                U.Add(new Upgrade { id = "cp" + k, n = CPN[k], c = c, k = "click", e = new UpEffect { t = "clickPct", v = 0.01 }, need = S => S.run >= c * 0.25 && S.clicks >= 25 });
            }
            object[][] SW = { new object[] { "小さな群れ", 25, 3e3 }, new object[] { "にぎわう群れ", 50, 8e4 }, new object[] { "光の回遊", 100, 3e7 }, new object[] { "大回遊", 175, 5e9 },
                new object[] { "海を覆う群れ", 250, 1e12 }, new object[] { "群れの王国", 350, 5e14 }, new object[] { "無数の灯", 450, 2e17 }, new object[] { "光の海", 600, 1e20 } };
            for (int k = 0; k < SW.Length; k++)
            {
                int n = (int)SW[k][1];
                U.Add(new Upgrade { id = "sw" + k, n = (string)SW[k][0], c = (double)SW[k][2], k = "global", e = new UpEffect { t = "global", m = 1.25 }, need = S => GameCore.Tot(S.own) >= n, hint = "生物を合計" + n + "体" });
            }
            object[][] SY = { new object[] { 1, 3, "ちらつく星座" }, new object[] { 2, 5, "虹の珊瑚" }, new object[] { 4, 7, "灯台守の釣り人" }, new object[] { 6, 9, "地熱の鼓動" }, new object[] { 8, 10, "星を歌う鯨" }, new object[] { 0, 11, "見つめ返す粒" } };
            for (int k = 0; k < SY.Length; k++)
            {
                int a = (int)SY[k][0], b = (int)SY[k][1];
                double c = Math.Max(P[a].c, P[b].c) * 30;
                U.Add(new Upgrade { id = "sy" + k, n = (string)SY[k][2], c = c, k = "syn", e = new UpEffect { t = "syn", a = a, b = b }, need = S => S.own[a] >= 15 && S.own[b] >= 15,
                    hint = P[a].n + "と" + P[b].n + "をそれぞれ15" + (P[a].u == P[b].u ? P[a].u : "") });
            }
            object[][] AU = { new object[] { "a0", "記憶の灯", 10, 1e6 }, new object[] { "a1", "記憶の潮", 25, 1e9 }, new object[] { "a2", "記憶の海", 45, 1e12 }, new object[] { "a3", "記憶の星", 65, 1e15 } };
            foreach (var x in AU)
            {
                int n = (int)x[2];
                U.Add(new Upgrade { id = (string)x[0], n = (string)x[1], c = (double)x[3], k = "ach", e = new UpEffect { t = "ach", v = 0.5 }, need = S => S.ach.Count >= n, hint = "実績を" + n + "個" });
            }
            object[][] GU = { new object[] { "g0", "幻魚の噂", 7.7e4, 3, "gf", 1.25 }, new object[] { "g1", "豊かな漁場", 7.7e6, 7, "gd", 1.5 }, new object[] { "g2", "幻魚の加護", 7.7e8, 17, "gp", 2.0 },
                new object[] { "g3", "光魚の群れ", 7.7e10, 37, "gf", 1.25 }, new object[] { "g4", "幻魚の王", 7.7e12, 77, "gd", 1.5 } };
            foreach (var x in GU)
            {
                int n = (int)x[3];
                U.Add(new Upgrade { id = (string)x[0], n = (string)x[1], c = (double)x[2], k = "gold", e = new UpEffect { t = (string)x[4], m = (double)x[5] }, need = S => S.gold >= n, hint = "光魚を" + n + "回つかまえる" });
            }
            foreach (var u in U) UI[u.id] = u;

            // ---------- abyss memory tree ----------
            object[][] TT = {
                new object[] { "t1", "光の記憶", "クリックの光 ×3", 1.0 }, new object[] { "t2", "夜の見張り", "留守中の効率 50%→100%、上限 4→12時間", 2.0 },
                new object[] { "t3", "先触れの泡", "幻の光魚が現れやすくなる（×1.4）", 3.0 }, new object[] { "t4", "残り火", "潜航後、夜光虫10・ウミホタル5・クシクラゲ1から始まる", 5.0 },
                new object[] { "t5", "やわらかな海流", "生物の価格 −10%", 8.0 }, new object[] { "t6", "自動化の触手", "強化の自動購入を使えるようになる", 12.0 },
                new object[] { "t7", "長い宴", "光魚の効果時間 ×1.5", 18.0 }, new object[] { "t8", "真珠の輝き", "真珠1粒の効果 4%→6%", 25.0 },
                new object[] { "t9", "自律繁殖", "生物の自動購入を使えるようになる", 35.0 }, new object[] { "t10", "記憶の共鳴", "実績ボーナス ×2", 50.0 },
                new object[] { "t11", "深き呼び声", "潜航で得る真珠 +25%", 75.0 }, new object[] { "t12", "契約の印", "強化の価格 −25%", 110.0 },
                new object[] { "t13", "光の王冠", "すべての光 ×2", 160.0 }, new object[] { "t14", "深淵の向こう", "すべての光 ×2", 300.0 },
                new object[] { "t15", "潮騒の歌", "幻の光魚が現れやすくなり（×1.25）、「豊漁」の光 ×3", 700.0 }, new object[] { "t16", "群れの記憶", "群れの強化の効果 +25%→+35%", 2000.0 },
                new object[] { "t17", "深海の時計", "留守中の上限 12→24時間", 6000.0 }, new object[] { "t18", "鯨の約束", "すべての光 ×3", 2e4 },
                new object[] { "t19", "星の記憶", "真珠1粒の効果 +2%", 7e4 }, new object[] { "t20", "底なしの闇", "すべての光 ×3", 2.5e5 },
                new object[] { "t21", "光の血脈", "生物の価格 −15%", 1e6 }, new object[] { "t22", "光そのもの", "すべての光 ×5", 4e6 }
            };
            foreach (var x in TT) T.Add(new TreeNode { id = (string)x[0], n = (string)x[1], d = (string)x[2], c = (double)x[3] });

            // ---------- trials ----------
            C.Add(new Trial { id = "k1", n = "孤独な灯", d = "どの生物も10ずつまでしか迎えられない", g = 1e9, r = "生物の価格 −10%" });
            C.Add(new Trial { id = "k2", n = "無音の海", d = "ランタンに触れても光が出ない", g = 1e11, r = "すべての光 ×2" });
            C.Add(new Trial { id = "k3", n = "真珠の眠り", d = "真珠の効果がはたらかない", g = 1e13, r = "真珠1粒の効果 +2%" });
            C.Add(new Trial { id = "k4", n = "強化なき海", d = "強化を買えない", g = 1e15, r = "群れの強化の効果 さらに +10%" });
            C.Add(new Trial { id = "k5", n = "幻のない海", d = "光魚が現れず、実績ボーナスもはたらかない", g = 1e18, r = "実績ボーナス ×1.5" });
            C.Add(new Trial { id = "k6", n = "荒波", d = "生物の価格の上がり方がきつくなる（×1.15→×1.22）", g = 1e20, r = "生物の価格の上がり方 ×1.15→×1.14" });
            foreach (var c in C) CI[c.id] = c;

            // ---------- achievements ----------
            string[] LN = { "最初の灯り", "小さな灯火", "光の群れ", "満ちる海", "輝く海原", "光の大洋", "星の海", "銀河の灯", "光の神話", "果てなき光" };
            double[] LV = { 1e2, 1e4, 1e6, 1e8, 1e10, 1e12, 1e14, 1e16, 1e18, 1e21 };
            for (int k = 0; k < LV.Length; k++) { double v = LV[k]; Ach("l" + k, LN[k], "累計で光を " + Num(v) + " 集める", (S, D, now) => S.life >= v); }
            string[] RN = { "ほのかな流れ", "光の潮流", "光の滝", "光の嵐", "光の奔流", "光の津波", "光の特異点" };
            double[] RV = { 10, 1e3, 1e5, 1e7, 1e9, 1e11, 1e13 };
            for (int k = 0; k < RV.Length; k++) { double v = RV[k]; Ach("r" + k, RN[k], "光/秒が " + Num(v) + " に届く", (S, D, now) => D.lps >= v); }
            object[][] KC = { new object[] { 100, "つつく指" }, new object[] { 1000, "働く指" }, new object[] { 5000, "光を叩く者" } };
            for (int k = 0; k < KC.Length; k++) { int v = (int)KC[k][0]; Ach("k" + k, (string)KC[k][1], "ランタンに " + v + " 回触れる", (S, D, now) => S.clicks >= v); }
            object[][] KL = { new object[] { 1e6, "指先の灯" }, new object[] { 1e10, "神の指" } };
            for (int k = 0; k < KL.Length; k++) { double v = (double)KL[k][0]; Ach("kl" + k, (string)KL[k][1], "クリックで累計 " + Num(v) + " の光", (S, D, now) => S.clickLux >= v); }
            for (int pi = 0; pi < P.Count; pi++)
            {
                var p = P[pi]; int i = pi;
                Ach("o" + i + "a", p.n + "との出会い", p.n + "を1" + p.u + "迎える", (S, D, now) => S.own[i] >= 1);
                Ach("o" + i + "b", p.n + "の群れ", p.n + "を50" + p.u, (S, D, now) => S.own[i] >= 50);
                Ach("o" + i + "c", p.n + "の王国", p.n + "を150" + p.u, (S, D, now) => S.own[i] >= 150);
            }
            Ach("all", "深海図鑑", "12種すべての生物をそろえる", (S, D, now) => S.own.All(x => x > 0));
            object[][] TO = { new object[] { 100, "にぎやかな海" }, new object[] { 300, "満員の海" }, new object[] { 600, "生命の海" }, new object[] { 1000, "無限の群れ" } };
            for (int k = 0; k < TO.Length; k++) { int v = (int)TO[k][0]; Ach("to" + k, (string)TO[k][1], "生物を合計 " + v + " 体", (S, D, now) => GameCore.Tot(S.own) >= v); }
            object[][] UU = { new object[] { 10, "工夫の始まり" }, new object[] { 30, "研究者" }, new object[] { 60, "海洋博士" }, new object[] { 100, "深海の賢者" } };
            for (int k = 0; k < UU.Length; k++) { int v = (int)UU[k][0]; Ach("u" + k, (string)UU[k][1], "強化を " + v + " 個そろえる", (S, D, now) => S.ups.Count >= v); }
            object[][] GG = { new object[] { 1, "幻を見た" }, new object[] { 7, "幻魚の友" }, new object[] { 27, "幻魚の使い" }, new object[] { 77, "幻魚の王" } };
            for (int k = 0; k < GG.Length; k++) { int v = (int)GG[k][0]; Ach("g" + k, (string)GG[k][1], "幻の光魚を " + v + " 回つかまえる", (S, D, now) => S.gold >= v); }
            object[][] DD = { new object[] { 1, "はじめての潜航" }, new object[] { 3, "深みへ" }, new object[] { 7, "潜航士" }, new object[] { 15, "深淵の住人" } };
            for (int k = 0; k < DD.Length; k++) { int v = (int)DD[k][0]; Ach("d" + k, (string)DD[k][1], v + " 回潜航する", (S, D, now) => S.dives >= v); }
            object[][] PE = { new object[] { 10, "真珠の小箱" }, new object[] { 100, "真珠の首飾り" }, new object[] { 1000, "真珠の王冠" } };
            for (int k = 0; k < PE.Length; k++) { int v = (int)PE[k][0]; Ach("pe" + k, (string)PE[k][1], "真珠を累計 " + v + " 粒", (S, D, now) => S.pE >= v); }
            object[][] ZZ = { new object[] { 200, "薄明層へ" }, new object[] { 1000, "漸深層へ" }, new object[] { 4000, "深海層へ" }, new object[] { 6000, "超深海層へ" }, new object[] { 10000, "海の底の底" } };
            for (int k = 0; k < ZZ.Length; k++) { int v = (int)ZZ[k][0]; Ach("z" + k, (string)ZZ[k][1], "深度 " + v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " m に届く", (S, D, now) => GameCore.Depth(S.life) >= v); }
            Ach("end", "海溝の底", "深度 10,994 m、海のいちばん深い場所に届く", (S, D, now) => GameCore.Depth(S.life) >= 10994);
            for (int k = 0; k < C.Count; k++) { var c = C[k]; Ach("ch" + k, "試練：" + c.n, "試練「" + c.n + "」を乗りこえる", (S, D, now) => S.chDone.Contains(c.id)); }
            Ach("chall", "試練の覇者", "すべての試練を乗りこえる", (S, D, now) => C.All(c => S.chDone.Contains(c.id)));
            object[][] TR = { new object[] { 14, "記憶の継承者" }, new object[] { 22, "深淵そのもの" } };
            for (int k = 0; k < TR.Length; k++) { int v = (int)TR[k][0]; Ach("tr" + k, (string)TR[k][1], "深淵の記憶を " + v + " 個そろえる", (S, D, now) => S.tree.Count >= v); }
            Ach("owl", "夜ふかしの灯", "午前2時から4時のあいだに光を集める", (S, D, now) => { int h = GameCore.LocalHour(now); return h >= 2 && h < 4 && S.clicks > 0; });
            Ach("net", "大漁の網", "一度に100体以上の生き物を迎える", (S, D, now) => S.maxBuy >= 100);
            Ach("miss", "見送った幻", "幻の光魚を10回見のがす", (S, D, now) => S.miss >= 10);
            Ach("fast", "早潜り", "潜航してから5分以内に光/秒 " + Num(1000000) + " に届く", (S, D, now) => S.dives > 0 && now - S.tRun < 300000 && D.lps >= 1e6);
            Ach("fz", "光の祝祭", "光の奔流と閃光の指先を同時に起こす", (S, D, now) => now < S.fx.f && now < S.fx.c);
            Ach("bs", "指が止まらない", "1秒間に10回触れる", (S, D, now) => S.burst >= 10);
            Ach("nd", "静かな海", "一度も触れずに光/秒 1,000 に届く（この潜航中）", (S, D, now) => S.runClicks == 0 && D.lps >= 1000);
            object[][] RQ = { new object[] { 10, "依頼人の友" }, new object[] { 50, "海の便利屋" } };
            for (int k = 0; k < RQ.Length; k++) { int v = (int)RQ[k][0]; Ach("rq" + k, (string)RQ[k][1], "依頼を " + v + " 件果たす", (S, D, now) => S.reqN >= v); }
            Ach("rb", "虹を見た", "虹色の光魚をつかまえる", (S, D, now) => S.rb >= 1);
            Ach("lp0", "星になった光", "はじめて還流する", (S, D, now) => S.loops >= 1);
            Ach("lp1", "星座の語り部", "8つの星座をすべて結ぶ", (S, D, now) => S.cons.Count >= 8);
            foreach (var a in A) AI[a.id] = a;

            // ---------- constellations ----------
            K.Add(new Constellation { id = "c1", n = "記憶の継承", d = "還流しても深淵の記憶を失わない", c = 15 });
            K.Add(new Constellation { id = "c6", n = "目覚めの触手", d = "強化と生物の自動購入を、記憶なしで使える", c = 2 });
            K.Add(new Constellation { id = "c4", n = "長い夜", d = "留守中の効率100%、上限48時間", c = 3 });
            K.Add(new Constellation { id = "c3", n = "星の潮", d = "光魚が現れやすくなり（×1.5）、依頼のお礼 ×2", c = 4 });
            K.Add(new Constellation { id = "c2", n = "真珠の海", d = "潜航で得る真珠 ×2", c = 5 });
            K.Add(new Constellation { id = "c5", n = "光の祖", d = "すべての光 ×3", c = 10 });
            K.Add(new Constellation { id = "c7", n = "群星", d = "群れの強化の効果 さらに +15%", c = 25 });
            K.Add(new Constellation { id = "c8", n = "星の瞳", d = "実績ボーナス ×2", c = 40 });
            foreach (var k in K) KI[k.id] = k;
        }
    }
}
