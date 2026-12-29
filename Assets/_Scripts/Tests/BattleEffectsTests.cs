using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace MtgPaiGow.Core.Tests
{
    public class BattleEffectsTests
    {
        private static Card Creature(int power, int toughness, string name = "c") =>
            new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Creature", "", power, toughness);

        private static Card Spell(string name) => new Card(name, name, "fra", "Reality Fracture", Rarity.Common, "Instant", "");

        private static readonly Card Land = new Card("l", "l", "fra", "Reality Fracture", Rarity.Common, "Basic Land", "");

        // notes for cards whose name is given, written in the card notation
        private static System.Func<Card, IReadOnlyList<Ability>> Notes(params (string name, string line)[] cards)
        {
            var file = string.Join("\n", cards.Select(c => $"[fra] {c.name}\n{c.line}"));
            var parsed = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt")).Parse(file);
            return card => parsed.TryGetValue(card.SetCode + "|" + card.Name, out var a) ? a : null;
        }

        [Test]
        public void Fight_ASpellRemovesTheMostValuableEnemy_AndGivesNoBonus()
        {
            var notes = Notes(("Kill", "spell: destroy @creature"));
            var deck = new[] { Creature(1, 1), Spell("Kill"), Land };

            var round = Battle.Fight(deck, new[] { Creature(1, 1), Creature(4, 4), Land }, true, notes);

            Assert.AreEqual("destroy", round.Steps[0].Effect.Verb);
            Assert.AreEqual(1, round.Steps[0].Effect.Targets[0].Lane);
            CollectionAssert.AreEqual(new[] { (false, 1) }, round.Steps[0].Fallen);
            Assert.IsNull(round.Steps[0].Ai[1]);
            Assert.AreEqual(1, Battle.Attack(deck[0], deck, notes));
        }

        [Test]
        public void Fight_StopsAndAsks_UntilThePlayerHasChosen()
        {
            var notes = Notes(("Zap", "spell: damage 2 @any"));
            Card[] mine = { Spell("Zap"), Land, Land }, his = { Creature(1, 1), Creature(1, 2), Land };

            var waiting = Battle.Fight(mine, his, true, notes, _ => (int?)null);
            Assert.AreEqual(3, waiting.Pending.Options.Count(t => !t.Mine));
            Assert.IsEmpty(waiting.Steps);

            var done = Battle.Fight(mine, his, true, notes, c => c.Options.FindIndex(t => !t.Mine && t.Lane < 0));
            Assert.IsNull(done.Pending);
            Assert.AreEqual(3, done.Steps[0].AiLife);
        }

        [Test]
        public void Fight_UntilEndOfTurn_EndsAfterBothFirstTurns()
        {
            // 1/1 becomes 3/3 for two turns: it hits for 3 once, then for 1
            var notes = Notes(("Grow", "spell: pt +2/+2 @creature.you eot"));

            var round = Battle.Fight(new[] { Creature(1, 1), Spell("Grow"), Land }, new[] { Land, Land, Land }, true, notes);

            CollectionAssert.AreEqual(new[] { 5, 2, 1, 0 }, round.Steps.Select(s => s.AiLife));
        }

        [Test]
        public void Fight_ASpellWithoutTarget_WaitsAndAnEnterEffectCanWin()
        {
            var notes = Notes(("Kill", "spell: destroy @creature.opp"), ("Bolt", "etb: damage 5 @opp"));

            var idle = Battle.Fight(new[] { Spell("Kill"), Land, Land }, new[] { Land, Land, Land }, true, notes);
            Assert.IsEmpty(idle.Steps);

            var won = Battle.Fight(new[] { Creature(1, 1, "Bolt"), Land, Land }, new[] { Land, Land, Land }, false, notes);
            Assert.AreEqual(Outcome.Win, won.Outcome);
        }

        [Test]
        public void Fight_AStepItCannotPlayYet_LeavesTheSpellItsBonus()
        {
            var notes = Notes(("Look", "spell: draw 2 @you"));
            var deck = new[] { Creature(2, 2), Spell("Look"), Land };

            Assert.AreEqual(3, Battle.Attack(deck[0], deck, notes));
        }

        [Test]
        public void Fight_AModalSpell_AsksForTheModeThenTheTarget()
        {
            var notes = Notes(("Charm", "spell: choose 1\nmode: damage 3 @any\nmode: gain 2 @you"));
            Card[] mine = { Spell("Charm"), Land, Land }, his = { Creature(1, 3), Land, Land };

            var first = Battle.Fight(mine, his, true, notes, _ => (int?)null);
            Assert.AreEqual(2, first.Pending.Modes.Count);

            var answers = new Queue<int>(new[] { 1 });
            var healed = Battle.Fight(mine, his, true, notes, _ => answers.Count > 0 ? answers.Dequeue() : (int?)null);
            Assert.AreEqual(7, healed.Steps[0].PlayerLife);
        }

        [TestCase("etb: if(count(@creature.opp)>=2) damage 2 @opp", 5)]
        [TestCase("etb: if(count(@creature.opp)>=1) damage 2 @opp", 3)]
        [TestCase("etb: damage 1 @opp ; if(kicked) instead damage 4 @opp", 1)]
        [TestCase("etb: damage 1 @opp ; if(life(@you)<=2) instead damage 4 @opp", 4)]
        [TestCase("etb: draw 1 @you > damage 2 @opp", 5)]
        [TestCase("etb: damage count(@creature.you) @opp", 4)]
        [TestCase("cost: discard(1)\netb: damage 2 @opp", 5)]
        [TestCase("etb: draw 1 @player ; lose 2 @it", 5)]
        [TestCase("etb: exile @creature.opp ; raise @it ; damage 2 @opp", 5)]
        public void Fight_ConditionsCostsAndCounts(string lines, int aiLifeAfterOpening)
        {
            var notes = Notes(("Test", lines));

            // the AI starts and cannot attack, so the first recorded life is the one after the opening
            var round = Battle.Fight(new[] { Creature(1, 1, "Test"), Land, Land }, new[] { Creature(0, 9), Land, Land }, true, notes);

            Assert.AreEqual(aiLifeAfterOpening, round.Steps.FirstOrDefault(s => s.Effect != null)?.AiLife ?? Battle.Life);
        }

        [Test]
        public void Fight_TwoCreaturesFight()
        {
            var notes = Notes(("Duel", "spell: fight @creature.you @creature.opp"));

            var round = Battle.Fight(new[] { Creature(3, 4), Spell("Duel"), Land }, new[] { Creature(2, 3), Land, Land }, true, notes);

            CollectionAssert.AreEqual(new[] { (false, 0) }, round.Steps[0].Fallen);
        }

        [Test]
        public void Fight_ACreatureEnteringWithCounters_SurvivesAsZeroZero()
        {
            var notes = Notes(("Hydra", "etb: put +1/+1 X @self"));

            var round = Battle.Fight(new[] { Creature(0, 0, "Hydra"), Land, Land }, new[] { Land, Land, Land }, true, notes);

            Assert.AreEqual((3, 3), round.Steps[0].Mine[0]);
        }

        // every translated entry in one fight must neither throw nor loop
        [Test]
        public void Fight_EveryTranslatedCard_PlaysThrough()
        {
            var words = new CardNotes(File.ReadAllText("Assets/Data/card-words.txt"));
            var random = new System.Random(1);
            var all = new[] { "fra", "fin", "hob" }.SelectMany(s => words.Parse(File.ReadAllText($"Assets/Data/card-notes/{s}.txt"))).ToList();
            Assert.AreEqual(790, all.Count); // every distinct card of fra, fin and hob
            var notes = all.ToDictionary(p => p.Key, p => p.Value);
            Card Any()
            {
                var key = all[random.Next(all.Count)].Key.Split('|');
                bool creature = random.Next(2) == 0;
                return new Card(key[1], key[1], key[0], key[0], Rarity.Common, creature ? "Creature" : "Instant", "",
                                creature ? random.Next(1, 6) : (int?)null, creature ? random.Next(1, 6) : (int?)null);
            }
            for (int n = 0; n < 2000; n++)
                Battle.Fight(new[] { Any(), Any(), Any() }, new[] { Any(), Any(), Any() }, n % 2 == 0,
                             c => notes.TryGetValue(c.SetCode + "|" + c.Name, out var a) ? a : null);
        }
    }
}
