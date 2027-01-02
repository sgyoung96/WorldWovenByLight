using System;
using UnityEngine;

internal sealed class AriProgression
{
    private const string SaveKey = "ari.progression";
    private const string SeenFragmentsKey = "ari.status.seenFragments";
    internal const int ExchangeAmount = 100;
    internal const int AttackIncrease = 10;
    internal const int SkillCost = 100;
    internal const int MaxRank = 9;
    internal const int SlotCount = 2;
    internal const int SkillManaCost = 10;

    [Serializable]
    private sealed class State
    {
        public long fragmentsSpent;
        public int level = 1;
        public long experience;
        public int attack = 10;
        public int[] ranks = new int[AriSkills.All.Length];
        public int[] slots = new int[SlotCount];
    }

    private readonly State state;
    internal event Action Changed;
    internal event Action<int> LeveledUp;
    internal event Action<int> AttackIncreased;

    internal AriProgression()
    {
        string saved = PlayerPrefs.GetString(SaveKey);
        state = string.IsNullOrEmpty(saved) ? new State() : JsonUtility.FromJson<State>(saved) ?? new State();
        Array.Resize(ref state.ranks, AriSkills.All.Length);
        Array.Resize(ref state.slots, SlotCount);
    }

    internal int Level => state.level;
    internal long Experience => state.experience;
    internal long ExperienceToLevel => (long)ExchangeAmount * Level;
    internal int Attack => state.attack;
    internal int MaxHealth => 100 + (Level - 1) * 10;
    internal int MaxMana => 50 + (Level - 1) * 5;
    internal long Fragments => Math.Max(0L, MissionRepository.TotalLightFragments - state.fragmentsSpent);
    internal bool HasNewFragments => MissionRepository.TotalLightFragments > PlayerPrefs.GetInt(SeenFragmentsKey);
    internal int Rank(int skill) => state.ranks[skill];
    internal int Equipped(int slot) => state.slots[slot] - 1;

    internal void MarkFragmentsSeen()
    {
        PlayerPrefs.SetInt(SeenFragmentsKey, (int)Math.Min(int.MaxValue, MissionRepository.TotalLightFragments));
        PlayerPrefs.Save();
    }

    internal bool ExchangeExperience()
    {
        if (Fragments < 1)
            return false;

        state.experience += ExchangeAmount;
        bool leveledUp = state.experience >= ExperienceToLevel;
        if (leveledUp)
        {
            state.experience -= ExperienceToLevel;
            state.level++;
        }

        Save(1);
        if (leveledUp)
            LeveledUp?.Invoke(Level);
        return true;
    }

    internal bool ExchangeAttack()
    {
        if (Fragments < 1 || Attack > int.MaxValue - AttackIncrease)
            return false;

        state.attack += AttackIncrease;
        Save(1);
        AttackIncreased?.Invoke(AttackIncrease);
        return true;
    }

    internal bool ImproveSkill(int skill)
    {
        if (Fragments < SkillCost || Rank(skill) >= MaxRank)
            return false;

        state.ranks[skill]++;
        Save(SkillCost);
        return true;
    }

    internal void ToggleEquipment(int slot, int skill)
    {
        if (Rank(skill) == 0)
            return;

        int previousSlot = Array.IndexOf(state.slots, skill + 1);
        if (previousSlot >= 0)
            state.slots[previousSlot] = 0;
        if (previousSlot != slot)
            state.slots[slot] = skill + 1;
        Save(0);
    }

    internal int SkillDamage(int skill) => (int)Math.Min(int.MaxValue, (long)Attack * 10 * Rank(skill));

    private void Save(int cost)
    {
        state.fragmentsSpent += cost;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}

internal static class AriSkills
{
    internal readonly struct Skill
    {
        internal readonly string Name;
        internal readonly Color Color;

        internal Skill(string name, uint color)
        {
            Name = name;
            Color = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
        }
    }

    internal static readonly Skill[] All =
    {
        new("별빛 섬광", 0xffc385),
        new("서리 결정", 0x7acfff),
        new("여명의 방패", 0xffd471),
        new("빛의 마법진", 0xc29aff),
        new("은빛 깃털", 0xffbde7),
        new("황혼 소용돌이", 0xbe86ff),
        new("성광의 기둥", 0xa2b8ff),
        new("새벽 연꽃", 0xffa9be),
        new("달빛 고리", 0xae9bff),
        new("태양의 날개", 0xffc168)
    };
}
