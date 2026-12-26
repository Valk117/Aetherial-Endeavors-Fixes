using System;
using System.Runtime.CompilerServices;

namespace AetherialEndeavorsFixes
{
    // The original XML puts permanent stat effects in an enchantment's hit
    // effects. Apply its two -12 flat stealth bonuses only while wearing it.
    public static class ThiefEquipment
    {
        public const int EnchantmentId = -30442;
        sealed class State
        {
            public Stat DetectStat, VisualStat;
            public StatStack Detect, Visual;
        }
        static readonly ConditionalWeakTable<CharacterStats,State> states = new ConditionalWeakTable<CharacterStats,State>();

        public static void Refresh(CharacterStats stats, Character character, Stat detect, Stat visual)
        {
            if (stats == null) return;
            bool worn = false;
            if (character != null && character.Inventory != null && character.Inventory.Equipment != null)
            {
                var bag = character.Inventory.Equipment.GetEquippedItem(EquipmentSlot.EquipmentSlotIDs.Back) as Equipment;
                worn = bag != null && bag.ActiveEnchantmentIDs != null && bag.ActiveEnchantmentIDs.Contains(EnchantmentId);
            }
            State state;
            if (states.TryGetValue(stats, out state))
            {
                if (!worn || detect != state.DetectStat || visual != state.VisualStat)
                {
                    Stop(state); states.Remove(stats);
                    state = null;
                }
                else return; // Repeated equipment refreshes must not stack bonuses.
            }
            if (!worn || detect == null || visual == null) return;
            state = new State { DetectStat = detect, VisualStat = visual };
            try
            {
                state.Detect = detect.AddStack(new StatStack("AetherialFixes.Thief.Detect", -1f, -12f, null), false);
                state.Visual = visual.AddStack(new StatStack("AetherialFixes.Thief.Visual", -1f, -12f, null), false);
                if (state.Detect == null || state.Visual == null) throw new InvalidOperationException("Could not attach Thief stat bonuses.");
                detect.Update(); visual.Update();
                states.Add(stats,state);
            }
            catch { Stop(state); throw; }
        }

        static void Stop(State state)
        {
            if (state.Detect != null) state.Detect.Stop();
            if (state.Visual != null) state.Visual.Stop();
            if (state.DetectStat != null) state.DetectStat.Update();
            if (state.VisualStat != null) state.VisualStat.Update();
        }
    }
}
