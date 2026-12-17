// 深海ランタン — 計算部分（Scripts/Core）のテスト。Window > General > Test Runner の EditMode で実行できる。
using System;
using System.Linq;
using NUnit.Framework;
using DeepSeaLantern.Core;

namespace DeepSeaLantern.Tests
{
    public class CoreTests
    {
        const double Now = 1.7e12;

        static GameState Played()
        {
            var S = GameCore.NewState(Now);
            S.lux = 12345.5; S.run = 20000; S.life = 3e7; S.own[0] = 25; S.own[3] = 4; S.pmax[0] = 25;
            S.ups.Add(GameData.U[0].id); S.ach.Add(GameData.A[0].id);
            S.pE = 7; S.dives = 2; S.clicks = 321; S.set.fmt = "en"; S.set.vol = 0.35; S.set.skin = "sea";
            S.req = new Request { k = "click", goal = 70, @base = 300, t0 = Now };
            S.dlog.Add(new DiveLog { n = 1, sec = 600, g = 3, run = 5e6, ch = "" });
            return GameCore.FixState(S, Now);
        }

        [Test]
        public void Json_RoundTrip_KeepsProgress()
        {
            var a = Played();
            var b = SaveCodec.FromJson(SaveCodec.ToJson(a), Now);
            Assert.AreEqual(a.lux, b.lux);
            Assert.AreEqual(a.life, b.life);
            CollectionAssert.AreEqual(a.own, b.own);
            CollectionAssert.AreEquivalent(a.ups, b.ups);
            CollectionAssert.AreEquivalent(a.ach, b.ach);
            Assert.AreEqual(a.pE, b.pE);
            Assert.AreEqual(a.dives, b.dives);
            Assert.AreEqual(a.clicks, b.clicks);
            Assert.AreEqual("en", b.set.fmt);
            Assert.AreEqual(0.35, b.set.vol);
            Assert.AreEqual("sea", b.set.skin);
            Assert.AreEqual("click", b.req.k);
            Assert.AreEqual(300, b.req.@base);
            Assert.AreEqual(1, b.dlog.Count);
        }

        [Test]
        public void Export_RoundTrip_UsesBrowserPrefix()
        {
            var a = Played();
            string s = SaveCodec.Export(a);
            StringAssert.StartsWith("SKL1:", s);
            var b = SaveCodec.Import("  " + s + "\n", Now);
            Assert.AreEqual(a.life, b.life);
            CollectionAssert.AreEqual(a.own, b.own);
        }

        [Test]
        public void Corrupt_Save_Throws_So_Caller_Can_Keep_The_File()
        {
            Assert.Catch(() => SaveCodec.FromJson("{\"v\":1,\"lux\":12", Now));
            Assert.Catch(() => SaveCodec.FromJson("not json", Now));
            Assert.Catch(() => SaveCodec.FromJson("{\"v\":1}", Now)); // own / life がない
            Assert.Catch(() => SaveCodec.Import("SKL1:%%%", Now));
        }

        [Test]
        public void Old_Save_With_Fewer_Creatures_Is_Padded()
        {
            var b = SaveCodec.FromJson("{\"life\":10,\"own\":[3,1]}", Now);
            Assert.AreEqual(GameData.P.Count, b.own.Length);
            Assert.AreEqual(3, b.own[0]);
            Assert.AreEqual(GameData.P.Count, b.pmax.Length);
        }

        [Test]
        public void Data_Counts_Match_Browser_Version()
        {
            Assert.AreEqual(12, GameData.P.Count);
            Assert.AreEqual(141, GameData.U.Count);
            Assert.AreEqual(105, GameData.A.Count);
            Assert.AreEqual(22, GameData.T.Count);
            Assert.AreEqual(GameData.U.Count, GameData.U.Select(u => u.id).Distinct().Count(), "強化の id が重複している");
            Assert.AreEqual(GameData.A.Count, GameData.A.Select(a => a.id).Distinct().Count(), "実績の id が重複している");
        }

        [Test]
        public void Buying_With_No_Cap_Works()
        {
            // 上限なし（D.cap = +∞）でも買えること（以前 ∞ → long の変換で買えなくなっていた）
            var S = GameCore.NewState(Now); S.lux = 1e6;
            var D = GameCore.Recalc(S);
            Assert.IsTrue(double.IsPositiveInfinity(D.cap));
            Assert.IsTrue(GameCore.BuyP(S, D, 0, 1));
            Assert.AreEqual(1, S.own[0]);
            long k = GameCore.MaxP(S, D, 0);
            Assert.Greater(k, 0);
            Assert.LessOrEqual(GameCore.CostP(S, D, 0, k), S.lux);
        }

        [Test]
        public void Dive_Resets_Run_But_Keeps_Pearls()
        {
            var S = Played(); S.life = 1e9;
            double g = GameCore.PearlGain(S);
            Assert.Greater(g, 0);
            double before = S.pE;
            GameCore.Dive(S, Now);
            Assert.AreEqual(before + g, S.pE);
            Assert.AreEqual(0, S.lux);
            Assert.AreEqual(0, S.own.Sum());
            Assert.AreEqual(0, GameCore.PearlGain(S), "潜った直後にもう一度潜っても真珠は増えない");
        }

        [TestCase(0, "jp", "0")]
        [TestCase(12340, "jp", "1.234万")]
        [TestCase(1500, "en", "1.50K")]
        [TestCase(2.5e6, "sci", "2.50e6")]
        [TestCase(double.NaN, "jp", "0")]
        [TestCase(double.PositiveInfinity, "en", "∞")]
        public void NumberFormat_Fmt(double n, string mode, string expected)
        {
            Assert.AreEqual(expected, NumberFormat.Fmt(n, mode));
        }

        [Test]
        public void NumberFormat_Time()
        {
            Assert.AreEqual("5秒", NumberFormat.Time(5));
            Assert.AreEqual("2分5秒", NumberFormat.Time(125));
            Assert.AreEqual("1時間1分", NumberFormat.Time(3660));
        }
    }
}
