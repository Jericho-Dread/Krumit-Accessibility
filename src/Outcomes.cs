using System;
using HarmonyLib;
using UnityEngine;
using Code.dungeon.effects;
using static KrumitAccess.Words;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        readonly ActionFeed feed = new ActionFeed();
        bool inRound, enemyActing, allyDefeatAnnounced;
        Unit roundActor;
        Monster roundEnemy;
        int initialBlock;
        Tile usedCard;
        readonly Tile[] autoRemoved = new Tile[8];
        int nextRemoved;

        static bool Playing => Enabled && Run?.Hero != null &&
            (Run.AreInitialTasksCompleted || Run.Battle != null || Run.CurrentTutorial != null);
        static string Who(Unit unit) => unit is Hero ? "You" :
            unit is Minion pet ? "Your " + Cards.Name(pet) :
            unit is Monster mob ? Cards.Name(mob) : null;

        void ResetActions()
        {
            inRound = enemyActing = false;
            roundActor = null;
            roundEnemy = null;
            ClearForecast();
            usedCard = null;
            Array.Clear(autoRemoved, 0, autoRemoved.Length);
            feed.Clear();
        }

        void FlushActions()
        {
            var run = Run;
            if (run != dungeon)
            {
                dungeon = run;
                arrivals.NewDungeon();
                ClearTargets();
                ResetActions();
                previousHp = run?.Hero?.CurrentHp ?? 0;
                previousGold = run?.Gold ?? 0;
                cell = 0;
                if (!MainOpen) ContextChanged(Top, BoardOpen);
            }
            if (run?.Hero != null)
            {
                int hp = run.Hero.CurrentHp;
                int gold = run.Gold;
                if (Playing)
                {
                    // Some card costs, swaps and passives write directly to the stats.
                    // Damage and heal events have already advanced the HP baseline.
                    if (hp != previousHp)
                        feed.Add(ActionFeed.Heal("You", previousHp, hp, run.Hero.MaxHp, inRound));
                    if (gold != previousGold)
                        feed.Add((gold > previousGold ? "Gained " : "Spent ") + Math.Abs(gold-previousGold) + " gold. Now " + gold);
                }
                previousHp = hp;
                previousGold = gold;
                if (inRound && (Enemy != roundEnemy || Top is DungeonCompletionView)) FinishRound();
            }
            if (!feed.Pending) return;
            bool interrupt = feed.Interrupt;
            string actions = feed.Flush();
            if (!(Top is DungeonCompletionView) && !(Top is BossIntroScene)) Say(actions, interrupt);
        }

        // The order of these events comes from the combat coroutine, including
        // quick attacks. Never call the game's damage prediction routines here.
        [HarmonyPrefix, HarmonyPatch(typeof(AttackEnemyTask), nameof(AttackEnemyTask.Play))]
        static void BeginRound(Unit ____activeUnitAtTimeOfAttack, Monster ____monster)
        {
            if (!Playing || ____monster == null || ____monster.CurrentHp <= 0 || Hero.CurrentHp <= 0) return;
            instance.FinishRound();
            instance.ClearForecast();
            instance.inRound = true;
            instance.roundActor = ____activeUnitAtTimeOfAttack;
            instance.allyDefeatAnnounced = false;
            instance.roundEnemy = ____monster;
            instance.enemyActing = false;
            instance.usedCard = null;
            instance.feed.Begin();
            if (!instance.muted) instance.voice?.Stop();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Effect), nameof(Effect.NotifyMonsterBeginAttack))]
        static void MonsterTurn()
        {
            if (!Playing || Enemy == null) return;
            try
            {
                instance.enemyActing = true;
                instance.initialBlock = Enemy.Block;
                var attack = Enemy.CurrentAttack;
                if (attack == null) return;
                if (attack.IsNoop) instance.feed.Add(Cards.Name(Enemy) + " skips its attack");
                else if (!string.IsNullOrWhiteSpace(attack.Name) &&
                         !string.Equals(attack.Name, "Attack", StringComparison.OrdinalIgnoreCase))
                    instance.feed.Add(Cards.Name(Enemy) + " uses " + attack.Name);
                else if (attack.IsQuick) instance.feed.Add(Cards.Name(Enemy) + " attacks first");
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(AttackEnemyTask), nameof(AttackEnemyTask.AfterMonsterAttack))]
        static void EndMonsterTurn(Monster monster)
        {
            if (!Playing) return;
            try
            {
                if (!instance.enemyActing) instance.feed.Add(Cards.Name(monster) + " cannot attack");
                else if (monster.Block > instance.initialBlock)
                    instance.feed.Add(Cards.Name(monster) + " gains " + (monster.Block - instance.initialBlock) + " block");
                instance.enemyActing = false;
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Effect), nameof(Effect.NotifyOnAfterAttackPhase))]
        static void EndRound()
        {
            if (!Enabled || !instance.inRound) return;
            if (Run?.Battle?.ShouldContinueBattle != true || Hero.CurrentHp <= 0 || instance.roundEnemy.CurrentHp <= 0)
                instance.FinishRound();
        }

        // If combat continues, the game still resolves queued special effects
        // after the attack phase. Read the totals when it hands control back.
        [HarmonyPrefix, HarmonyPatch(typeof(BattleScene), nameof(BattleScene.ShowFightButton))]
        static void FightReady()
        {
            if (Enabled) instance.FinishRound();
        }

        // Lethal exchanges can skip the ordinary end-of-phase notification.
        [HarmonyPrefix, HarmonyPatch(typeof(EndMonsterBattleTask), nameof(EndMonsterBattleTask.Execute))]
        static void BattleEnding()
        {
            if (!Enabled) return;
            instance.FinishRound();
            instance.ClearForecast();
        }

        void FinishRound()
        {
            if (!inRound) return;
            inRound = enemyActing = false;
            try
            {
                if (roundEnemy == null || Hero == null) return;
                var ally = roundActor as Minion;
                if (Hero.CurrentHp != previousHp)
                {
                    feed.Add(ActionFeed.Heal("You", previousHp, Hero.CurrentHp, Hero.MaxHp, true));
                    previousHp = Hero.CurrentHp;
                }
                feed.Add(ActionFeed.RoundHealth(Hero.CurrentHp, Cards.Name(roundEnemy), roundEnemy.CurrentHp,
                    Who(ally), ally?.CurrentHp ?? 0, allyDefeatAnnounced));
            }
            catch (Exception ex) { Report(ex); }
            finally { roundActor = null; roundEnemy = null; }
        }

        struct BeforeHit
        {
            public int Hp, Armor;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(DealDamageTask), nameof(DealDamageTask.Execute))]
        static void BeforeDamage(Unit defender, out BeforeHit __state)
        {
            __state = default;
            if (!Playing || defender == null) return;
            try
            {
                __state.Hp = defender.CurrentHp;
                __state.Armor = (defender as Monster)?.Armor ?? 0;
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(DealDamageTask), nameof(DealDamageTask.Execute))]
        static void Damage(Unit defender, Unit attacker, int damageAmount, bool isPiercing, DamageType damageType, BeforeHit __state)
        {
            if (!Enabled || __state.Hp <= 0) return;
            try
            {
                int hp = defender.CurrentHp;
                if (defender is Hero) instance.previousHp = hp;
                int armorLost = Math.Max(0, __state.Armor - ((defender as Monster)?.Armor ?? 0));
                bool blocked = damageAmount > 0 && hp == __state.Hp && armorLost == 0 &&
                    !isPiercing && defender.BlockAmount >= damageAmount;
                string kind = damageType == DamageType.Physical || damageType == DamageType.None
                    ? "" : damageType.ToString().ToLowerInvariant();
                string source = Who(attacker);
                // The self-damage part of a monster move passes the opposing unit
                // as attacker, even though the monster damages itself.
                if (instance.enemyActing && defender == Enemy && damageType == DamageType.Physical &&
                    isPiercing && Enemy.CurrentAttack?.SelfDamage != 0)
                {
                    source = null;
                    kind = "self";
                }
                if (damageType == DamageType.Physical && (attacker is Monster m && m.CurrentAttack?.IsPiercing == true ||
                    isPiercing && source != null)) kind = "piercing";
                instance.feed.Add(ActionFeed.Hit(source, Who(defender), __state.Hp, hp, armorLost, blocked, kind, instance.inRound));
                if (hp <= 0 && defender is Minion && ReferenceEquals(defender, instance.roundActor))
                    instance.allyDefeatAnnounced = true;
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(HealTask), nameof(HealTask.Execute))]
        static void BeforeHealing(Unit unit, out int __state)
        {
            __state = 0;
            if (!Playing || unit == null) return;
            try { __state = unit.CurrentHp; }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HealTask), nameof(HealTask.Execute))]
        static void Healing(Unit unit, int amount, Tile sourceTile, int __state)
        {
            if (!Enabled || __state <= 0 || amount == 0) return;
            try
            {
                if (unit is Hero) instance.previousHp = unit.CurrentHp;
                string source = sourceTile != null && sourceTile != instance.usedCard ? Cards.Name(sourceTile) : "";
                instance.feed.Add(Join(source, ActionFeed.Heal(Who(unit), __state, unit.CurrentHp, unit.MaxHp, instance.inRound)));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(UnitDelegate), nameof(UnitDelegate.ApplyBuff))]
        static void BeforeStatus(Unit unit, Buff buff, out int __state)
        {
            __state = int.MinValue;
            if (!Playing || unit == null || buff?.Id == null) return;
            try { __state = unit.Buffs.TryGetValue(buff.Id, out var old) ? old.Level : -1; }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(UnitDelegate), nameof(UnitDelegate.ApplyBuff))]
        static void Status(Unit unit, Buff buff, int __state)
        {
            if (!Enabled || __state == int.MinValue) return;
            try
            {
                if (!unit.Buffs.TryGetValue(buff.Id, out var applied) || applied.Level == __state) return;
                var name = string.IsNullOrEmpty(applied.Name) ? Label(applied.Id) : applied.Name;
                instance.feed.Add(Who(unit) + (unit is Hero ? " gain " : " gains ") + name +
                    (applied.IsStackable ? " " + applied.NumberRepresentation : ""));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        // Suppress only the automatic cleanup of a consumed or exhausted card.
        // A manual unequip must still interrupt and announce immediately.
        bool AutomaticDeselection(Tile tile) => tile == usedCard || Array.IndexOf(autoRemoved, tile) >= 0 ||
            tile is Minion ally && ally.Hp != null && ally.CurrentHp <= 0;
        void MarkRemoved(Tile tile)
        {
            autoRemoved[nextRemoved] = tile;
            nextRemoved = (nextRemoved + 1) % autoRemoved.Length;
        }

        void StartUse(Tile card, Tile target)
        {
            usedCard = card;
            feed.Begin();
            feed.Add("Used " + Cards.Name(card) + (target == null ? "" : " on " + Cards.Name(target)));
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ConfirmationButtonCommon), "MarkInProgress")]
        static void ConfirmUse(ConfirmationButtonCommon __instance)
        {
            if (!Playing || __instance.Tile == null) return;
            try { instance.StartUse(__instance.Tile, __instance.Tile.RequiresTarget ? Enemy : null); }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(TargetedEffect), "TileTargetBehavior_Targeted")]
        static void UseOnBoard(TargetedEffect __instance, TileView tileView)
        {
            if (!Playing || Enemy != null || __instance.Tile == null) return;
            try { instance.StartUse(__instance.Tile, tileView.Data); }
            catch (Exception ex) { instance.Report(ex); }
        }

        static Stat Charges(Tile tile) => (tile as Item)?.Durability ?? (tile as Ability)?.Durability;

        [HarmonyPrefix, HarmonyPatch(typeof(ExhaustTileTask), nameof(ExhaustTileTask.Execute))]
        static void BeforeUse(Tile tile, out int __state)
        {
            __state = Playing ? Charges(tile)?.Current ?? -1 : -1;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ExhaustTileTask), nameof(ExhaustTileTask.Execute))]
        static void Spent(Tile tile, int __state)
        {
            if (!Enabled || __state < 0) return;
            try
            {
                var stat = Charges(tile);
                if (stat == null) return;
                if (stat.Current <= 0) instance.MarkRemoved(tile);
                if (stat.Current >= __state || stat.Max >= 999) return;
                bool gear = Cards.Gear(tile);
                string name = Cards.Name(tile);
                if (tile == instance.usedCard && instance.feed.Pending && !gear)
                    instance.feed.Add(stat.Current <= 0 ? "Used up" : stat.Current + (stat.Current == 1 ? " use left" : " uses left"));
                else instance.feed.Add(ActionFeed.Durability(name, stat.Current, gear));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Effect), nameof(Effect.NotifyOnOtherTileAcquired))]
        static void Taken(Tile tile)
        {
            if (!Playing || tile == null) return;
            try
            {
                if (tile is Minion summon && summon.OriginalSource != null) return;
                if (!instance.inRound) instance.feed.Begin();
                int slot = Run.Belt.IndexOfTile(tile);
                instance.feed.Add((tile.SkipInventory ? "Activated " : "Took ") + Cards.Name(tile) +
                    (slot >= 0 ? ", slot " + (slot + 1) : ""));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Tile), nameof(Tile.OnDiscarded))]
        static void Discarded(Tile __instance)
        {
            if (!Playing) return;
            try
            {
                instance.feed.Begin();
                instance.feed.Add("Discarded " + Cards.Name(__instance));
            }
            catch (Exception ex) { instance.Report(ex); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(AddCompanionXp), nameof(AddCompanionXp.Apply), new Type[]{typeof(Companion), typeof(int)})]
        static void CompanionExperience(Companion companion, int amount)
        {
            if (!Playing || companion == null || amount <= 0) return;
            instance.feed.Add($"{Cards.Name(companion)} gained {amount} XP. {companion.CurrentXp} of {companion.XpToLevelUp}");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Companion), nameof(Companion.LevelUp))]
        static void CompanionLevel(Companion __instance)
        {
            if (Playing) instance.feed.Add(Cards.Name(__instance) + " leveled up");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Effect), nameof(Effect.NotifyMinionSummoned))]
        static void Summoned(Minion minion)
        {
            if (!Playing || minion == null) return;
            try
            {
                int slot = Run.Belt.IndexOfTile(minion);
                instance.feed.Add("Summoned " + Cards.Name(minion) + (slot >= 0 ? ", slot " + (slot + 1) : "") +
                    $". {minion.CurrentHp} HP, attack {minion.Attack}");
            }
            catch (Exception ex) { instance.Report(ex); }
        }
    }
}
