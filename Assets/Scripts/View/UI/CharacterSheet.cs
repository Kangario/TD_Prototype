using System;
using Game.Logic;
using UnityEngine.UIElements;
using Hero = Game.Logic.Characters;

namespace Game.View
{
    internal sealed class CharacterSheet : IDisposable
    {
        private readonly VisualElement rows, fill, tray;
        private readonly Label title, level, health, damage, armor, xp, points, hint;
        private readonly (CharacterAttribute attribute, Label value, Button add)[] fields;
        private Hero hero;
        private readonly Label rank;
        private readonly Button promote, cancel;
        private readonly ScrollView cards;
        private SkillId? selected;
        private bool choosing;
        private Button chosen;
        private long version;
        private (int level, int xp, int hp, int damage, int points, CharacterRank rank, bool ready) last;
        public VisualElement Panel { get; }

        internal CharacterSheet(VisualElement root)
        {
            Panel = root.Q("character-sheet");
            tray = root.Q("skill-tray");
            rows = Panel.Q("hero-attributes");
            fill = Panel.Q("hero-xp-fill");
            title = Panel.Q<Label>("hero-name");
            level = Panel.Q<Label>("hero-level");
            health = Panel.Q<Label>("hero-health");
            damage = Panel.Q<Label>("hero-damage");
            armor = Panel.Q<Label>("hero-armor");
            xp = Panel.Q<Label>("hero-xp");
            points = Panel.Q<Label>("hero-points");
            hint = Panel.Q<Label>("hero-hint");
            rank = Panel.Q<Label>("hero-rank");
            promote = Panel.Q<Button>("promote");
            cancel = Panel.Q<Button>("rank-cancel");
            cards = Panel.Q<ScrollView>("rank-cards");
            promote.clicked += Promote;
            cancel.clicked += Cancel;
            fields = new[]
            {
                Row(CharacterAttribute.Strength, "Melee", "+1 melee damage"),
                Row(CharacterAttribute.Agility, "Ranged", "+1 ranged damage"),
                Row(CharacterAttribute.Constitution, "Vitality",
                    $"+{CharacterProgression.HealthPerPoint} HP and +{CharacterProgression.ArmorPerPoint} armor"),
                Row(CharacterAttribute.Wisdom, "Cooldown", $"+{CharacterProgression.HastePerPoint}% skill haste, up to 50% shorter cooldowns"),
                Row(CharacterAttribute.Intelligence, "Skills", "+1 skill damage and flat damage bonuses")
            };
            rows.RegisterCallback<PointerLeaveEvent>(ResetHint);
        }

        private (CharacterAttribute, Label, Button) Row(CharacterAttribute attribute, string effect, string description)
        {
            var row = new VisualElement();
            row.AddToClassList("hero-line");
            var name = new Label(attribute.ToString());
            name.AddToClassList("attribute-name");
            var tag = new Label(effect);
            tag.AddToClassList("attribute-effect");
            var value = new Label();
            value.AddToClassList("attribute-value");
            var add = new Button(() =>
            {
                if (hero != null && hero.SpawnVersion == version && hero.Progression.Spend(attribute))
                    Refresh(hero);
            }) { text = "+", name = "add-" + attribute, focusable = false };
            add.AddToClassList("attribute-add");
            row.Add(name);
            row.Add(tag);
            row.Add(value);
            row.Add(add);
            row.RegisterCallback<PointerEnterEvent>(_ => hint.text = description);
            rows.Add(row);
            return (attribute, value, add);
        }

        private void ResetHint(PointerLeaveEvent evt)
        {
            if (choosing) return;
            hint.text = hero?.Progression.NextRank switch
            {
                CharacterRank.Veteran => "+1 skill slot and a personal name",
                CharacterRank.Commander => "+1 slot and a skill of your choice",
                CharacterRank.Hero => "+1 slot and +50% to all attributes",
                CharacterRank.Legend => "+1 slot, a chosen skill and +100% to all attributes",
                _ => "Highest rank reached"
            };
        }

        private void Promote()
        {
            if (hero == null || hero.SpawnVersion != version || !hero.Progression.CanPromote) return;
            if (hero.Progression.RequiresSkill && !choosing)
            {
                choosing = true;
                Panel.AddToClassList("choosing");
                hint.text = "Choose a skill to learn immediately";
                foreach (SkillId id in Enum.GetValues(typeof(SkillId)))
                {
                    if (id.Manual()) continue;
                    var entry = id.Entry(hero.Progression);
                    var button = new Button { name = "rank-" + id };
                    button.AddToClassList("rank-card");
                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("skill-icon");
                    icon.AddToClassList("skill-" + id);
                    button.Add(icon);
                    button.Add(new Label(entry.title));
                    button.clicked += () =>
                    {
                        chosen?.RemoveFromClassList("chosen");
                        chosen = button;
                        chosen.AddToClassList("chosen");
                        selected = id;
                        hint.text = entry.body;
                        UpdateButton();
                    };
                    cards.Add(button);
                }
                cards.scrollOffset = UnityEngine.Vector2.zero;
                UpdateButton();
                return;
            }
            if (hero.Progression.Promote(selected))
            {
                Cancel();
                Refresh(hero);
            }
        }

        private void Cancel()
        {
            Panel.RemoveFromClassList("choosing");
            choosing = false;
            selected = null;
            chosen = null;
            cards.Clear();
            ResetHint(null);
            UpdateButton();
        }

        private void UpdateButton()
        {
            if (hero == null) return;
            var p = hero.Progression;
            promote.style.display = p.NextRank.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            promote.SetEnabled(p.CanPromote && (!choosing || selected.HasValue));
            string action = choosing ? "Confirm" : p.NextRank.ToString();
            promote.text = $"{action}   /   {p.PromotionCost} gold";
        }

        internal void Refresh(Hero current)
        {
            if (current?.Progression.Eligible != true) current = null;
            bool changed = hero != current || version != (current?.SpawnVersion ?? 0);
            if (changed)
            {
                hero = current;
                version = current?.SpawnVersion ?? 0;
                Panel.style.display = hero == null ? DisplayStyle.None : DisplayStyle.Flex;
                tray.EnableInClassList("with-sheet", hero != null);
                Cancel();
            }
            if (hero == null) return;
            var progress = hero.Progression;
            var values = (progress.Level, (int)progress.Experience, hero.Stats.Health,
                hero.Combat.Parameters.Damage, progress.Points, progress.Rank, progress.CanPromote);
            if (!changed && values == last) return;
            last = values;
            UpdateButton();
            title.text = progress.Name ?? "Recruit";
            rank.text = progress.Rank.ToString();
            if (progress.AttributeBonus > 0) rank.text += $"   +{progress.AttributeBonus}% stats";
            level.text = $"Level {progress.Level}";
            health.text = $"HP  {last.hp}/{hero.Stats.MaxHealth}";
            armor.text = $"Armor  {progress.Armor}";
            damage.text = $"DMG  {last.damage}";
            xp.text = $"XP   {last.xp} / {progress.NextLevelXP}";
            fill.style.width = Length.Percent((float)(100 * progress.Experience / progress.NextLevelXP));
            points.text = progress.Points == 1 ? "1 point" : $"{progress.Points} points";
            foreach (var field in fields)
            {
                field.value.text = progress[field.attribute].ToString();
                field.add.SetEnabled(progress.CanSpend(field.attribute));
            }
        }

        public void Dispose()
        {
            promote.clicked -= Promote;
            cancel.clicked -= Cancel;
            Cancel();
            rows.UnregisterCallback<PointerLeaveEvent>(ResetHint);
            rows.Clear();
            Panel.style.display = DisplayStyle.None;
            tray.RemoveFromClassList("with-sheet");
        }
    }
}
