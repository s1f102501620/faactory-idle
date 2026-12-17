// 深海ランタン — ゲームの状態（UnityEngineに依存しない純粋なC#）
using System;
using System.Collections.Generic;

namespace DeepSeaLantern.Core
{
    public class Effects
    {
        public double f;      // 光の奔流が終わる時刻（ms）
        public double fm = 1; // 光の奔流の倍率
        public double c;      // 閃光の指先が終わる時刻（ms）
    }

    public class AutoBuy
    {
        public bool u; // 強化の自動購入
        public bool p; // 生物の自動購入
    }

    public class Settings
    {
        public string fmt = "jp";
        public bool snd = true;
        public bool fx = true;
        public bool bgm = true;
        public double vol = 0.7;
        public string amt = "1";
        public string tab = "life";
        public string skin = "auto";
    }

    public class Request
    {
        public string k;   // own / click / fish / lux / ups
        public int i;      // own のときの生物番号
        public double goal;
        public double @base;
        public double t0;
    }

    public class DiveLog
    {
        public int n;
        public double sec;
        public double g;
        public double run;
        public string ch = "";
    }

    public class GameState
    {
        public int v = 1;
        public double lux, run, life;
        public long[] own;
        public HashSet<string> ups = new HashSet<string>();
        public HashSet<string> ach = new HashSet<string>();
        public HashSet<string> tree = new HashSet<string>();
        public double pE, pS;
        public int dives;
        public long clicks, runClicks;
        public double clickLux;
        public int gold;
        public int burst;
        public double t0, tRun, last, play, maxLps, bestRun;
        public Effects fx = new Effects();
        public AutoBuy auto = new AutoBuy();
        public Settings set = new Settings();
        public double nextGold;
        public string ch = "";
        public HashSet<string> chDone = new HashSet<string>();
        public double end, endPlay;
        public long maxBuy;
        public int miss;
        public double[] pl;
        public long[] pmax;
        public Request req;
        public double reqNext;
        public int reqN;
        public double sE, sS;
        public int loops;
        public HashSet<string> cons = new HashSet<string>();
        public int lb, lh;
        public int seenP;
        public int rb;
        public List<DiveLog> dlog = new List<DiveLog>();
        public RogueState rg = new RogueState();

        public static double NowMs()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }
    }

    /// <summary>recalc で求める派生値（JSの D）</summary>
    public class Derived
    {
        public double[] pm, each, contrib;
        public double lps, cm, cp, G, gm, achM, pearlM, pe, ab, gf, gd, gp, swv, sandM;
        public long total;
        public int nA;
        public string ch;
        public double costM, upM, R, cap, offEff, offCap;
        public RogueMods rm;
    }
}
