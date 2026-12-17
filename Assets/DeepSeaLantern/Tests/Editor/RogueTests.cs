// 深海ランタン — ドパ要素（Scripts/Core/Rogue.cs）のテスト。Test Runner の EditMode で実行できる。
using System;
using System.Linq;
using NUnit.Framework;
using DeepSeaLantern.Core;

namespace DeepSeaLantern.Tests
{
    public class RogueTests
    {
        const double Now = 1.7e12;

        static GameState Fresh()
        {
            var S = GameCore.NewState(Now);
            S.own[0] = 20; S.own[1] = 5;
            return GameCore.FixState(S, Now);
        }

        [Test]
        public void Combo_GrowsWithinGap_AndResetsAfter()
        {
            var S = Fresh(); var D = GameCore.Recalc(S);
            for (int k = 0; k < 30; k++) Rogue.Click(S, D, Now + k * 500, 0.99);
            Assert.AreEqual(30, S.rg.combo);
            Assert.AreEqual(30, S.rg.comboMax);
            Rogue.Click(S, D, Now + 30 * 500 + 5000, 0.99);
            Assert.AreEqual(1, S.rg.combo);
            Assert.AreEqual(30, S.rg.comboMax);
        }

        [Test]
        public void Combo_ReportsMilestoneOnce()
        {
            var S = Fresh(); var D = GameCore.Recalc(S);
            int hits = 0;
            for (int k = 0; k < 60; k++) if (Rogue.Click(S, D, Now + k * 100, 0.99).milestone > 0) hits++;
            Assert.AreEqual(2, hits); // 25 と 50
        }

        [Test]
        public void Crit_MultipliesClick()
        {
            var S = Fresh(); var D = GameCore.Recalc(S);
            var normal = Rogue.Click(S, D, Now, 0.99);
            S.rg.comboT = 0; S.rg.combo = 0;
            var crit = Rogue.Click(S, D, Now + 10000, 0.0);
            Assert.IsFalse(normal.crit); Assert.IsTrue(crit.crit);
            Assert.AreEqual(normal.v * Rogue.CRIT_MUL, crit.v, 1e-9);
            Assert.AreEqual(1, S.rg.crits);
        }

        [Test]
        public void Gauge_Full_StartsFever_ThatBoostsLps()
        {
            var S = Fresh(); var D = GameCore.Recalc(S);
            double before = GameCore.LpsNow(S, D, Now);
            Assert.IsTrue(Rogue.AddGauge(S, D, 1, Now));
            Assert.IsTrue(Rogue.InFever(S, Now + 1000));
            Assert.AreEqual(before * Rogue.FEVER_POW, GameCore.LpsNow(S, D, Now + 1000), 1e-9);
            Assert.IsFalse(Rogue.InFever(S, Now + Rogue.FEVER_MS + 1));
            Assert.AreEqual(0, S.rg.fv);
            Assert.IsFalse(Rogue.AddGauge(S, D, 1, Now + 1000)); // 大発光中はたまらない
        }

        [Test]
        public void Draft_OpensAtThreshold_TakeAppliesRelic()
        {
            var S = Fresh(); var rnd = new Random(3);
            Assert.IsFalse(Rogue.DraftDue(S));
            S.run = Rogue.DRAFT_AT[0];
            Assert.IsTrue(Rogue.DraftDue(S));
            Rogue.OpenDraft(S, rnd.NextDouble);
            Assert.AreEqual(3, S.rg.offer.Count);
            Assert.AreEqual(3, S.rg.offer.Distinct().Count());
            Assert.IsFalse(Rogue.DraftDue(S));
            Assert.IsTrue(Rogue.Reroll(S, rnd.NextDouble));
            Assert.IsFalse(Rogue.Reroll(S, rnd.NextDouble)); // 引き直しは1回
            var id = S.rg.offer[0];
            Assert.IsNotNull(Rogue.Take(S, id));
            Assert.AreEqual(1, Rogue.Lv(S, id));
            Assert.AreEqual(1, S.rg.dr);
            Assert.IsTrue(S.rg.seen.Contains(id));
            Assert.AreEqual(0, S.rg.offer.Count);
        }

        [Test]
        public void Offer_NeverIncludesBlessingOfUnownedCreature()
        {
            var S = Fresh(); var rnd = new Random(1);
            for (int k = 0; k < 300; k++)
                foreach (var id in Rogue.MakeOffer(S, rnd.NextDouble))
                {
                    var x = Rogue.RI[id];
                    if (x.sp >= 0) Assert.Greater(S.own[x.sp], 0, id);
                }
        }

        [Test]
        public void Relics_ChangeDerivedValues()
        {
            var S = Fresh(); var D0 = GameCore.Recalc(S);
            S.rg.rel["glow"] = 1; S.rg.rel["sp0"] = 1; S.rg.rel["cheap"] = 1;
            var D1 = GameCore.Recalc(S);
            Assert.AreEqual(D0.each[0] * 4 * 1.3, D1.each[0], 1e-9);
            Assert.AreEqual(D0.each[1] * 1.3, D1.each[1], 1e-9);
            Assert.Less(GameCore.CostP(S, D1, 2, 1), GameCore.CostP(S, D0, 2, 1));
            S.rg.rel["curse"] = 1;
            var D2 = GameCore.Recalc(S);
            Assert.AreEqual(0, GameCore.ClickVal(S, D2, Now));
        }

        [Test]
        public void Dive_ClearsRunRelics_KeepsCodex()
        {
            var S = Fresh(); S.life = 1e9; S.run = 1e9;
            S.rg.rel["glow"] = 2; S.rg.seen.Add("glow"); S.rg.dr = 4; S.rg.fv = .5; S.rg.comboMax = 77;
            GameCore.Dive(S, Now);
            Assert.AreEqual(0, S.rg.rel.Count);
            Assert.AreEqual(0, S.rg.dr);
            Assert.AreEqual(0, S.rg.fv);
            Assert.IsTrue(S.rg.seen.Contains("glow"));
            Assert.AreEqual(77, S.rg.comboMax);
        }

        [Test]
        public void Save_RoundTrip_KeepsRogueState()
        {
            var S = Fresh();
            S.rg.rel["tap"] = 2; S.rg.seen.Add("tap"); S.rg.offer.AddRange(new[] { "glow", "crit", "fvd" });
            S.rg.fv = .42; S.rg.comboMax = 123; S.rg.crits = 9; S.rg.rareN[3] = 1; S.rg.dr = 2; S.rg.fvN = 4;
            var b = SaveCodec.FromJson(SaveCodec.ToJson(S), Now);
            Assert.AreEqual(2, Rogue.Lv(b, "tap"));
            CollectionAssert.AreEqual(S.rg.offer, b.rg.offer);
            Assert.AreEqual(.42, b.rg.fv, 1e-12);
            Assert.AreEqual(123, b.rg.comboMax);
            Assert.AreEqual(9, b.rg.crits);
            Assert.AreEqual(1, b.rg.rareN[3]);
            Assert.AreEqual(2, b.rg.dr);
            Assert.AreEqual(4, b.rg.fvN);
            Assert.IsTrue(b.rg.seen.Contains("tap"));
        }

        [Test]
        public void OldSave_WithoutRogueState_Loads()
        {
            var S = Fresh();
            string json = SaveCodec.ToJson(S);
            int i = json.IndexOf(",\"rg\":", StringComparison.Ordinal);
            Assert.Greater(i, 0);
            json = json.Substring(0, i) + "}";
            var b = SaveCodec.FromJson(json, Now);
            Assert.IsNotNull(b.rg);
            Assert.AreEqual(0, b.rg.rel.Count);
            Assert.Greater(b.rg.rareNext, 0);
        }

        [Test]
        public void RareHit_PaysByTier_AndLegendStartsFever()
        {
            var S = Fresh(); var D = GameCore.Recalc(S);
            double a = Rogue.RareHit(S, D, Now, 0).amt, b = Rogue.RareHit(S, D, Now, 2).amt;
            Assert.Greater(b, a);
            var r = Rogue.RareHit(S, D, Now, 3);
            Assert.IsTrue(r.feverStart);
            Assert.IsTrue(Rogue.InFever(S, Now + 1));
            Assert.AreEqual(1, S.rg.rareN[0]);
        }

        [Test]
        public void RollTier_CoversAllTiers()
        {
            Assert.AreEqual(0, Rogue.RollTier(0));
            Assert.AreEqual(3, Rogue.RollTier(0.999));
        }
    }
}
