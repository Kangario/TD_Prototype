using System;
using System.Collections.Generic;
using Game.Logic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.View
{
    internal sealed partial class SkillPanel : IDisposable
    {
        private readonly SkillInventory inventory;
        private readonly SimulationInput input;
        private readonly Room room;
        private readonly Action closeMenu;
        private readonly VisualElement root, bag, slots, choice, menu, tip;
        private readonly Label feedback;
        private readonly ScrollView items;
        private readonly CharacterSheet sheet;
        private readonly Dictionary<VisualElement, SkillToken> tokens = new();
        private readonly Dictionary<VisualElement, LearnedSkill> learned = new();
        private readonly List<(Label label, Func<double> seconds)> timers = new();
        private BaseEntity inspected;
        private long version;
        private int slotCount, learnedCount;
        private SkillToken focus, drag;
        private VisualElement ghost, handle;
        private int pointer;
        private float until;
        private readonly Button openShop, closeShop, buy;
        private SkillId selectedSkill;
        private bool shopping;

        internal SkillPanel(VisualElement root, SimulationGrid grid, SimulationInput input, Action closeMenu)
        {
            this.root = root;
            this.input = input;
            this.closeMenu = closeMenu;
            room = grid.Core.Room;
            inventory = room.Inventory;
            bag = root.Q("skill-bag");
            items = root.Q<ScrollView>("skill-items");
            slots = root.Q("skill-slots");
            choice = root.Q("skill-choice");
            openShop = root.Q<Button>("open-shop");
            closeShop = root.Q<Button>("close-shop");
            buy = root.Q<Button>("shop-buy");
            openShop.clicked += OpenShop;
            closeShop.clicked += CloseShop;
            buy.clicked += Buy;
            foreach (SkillGrade grade in Enum.GetValues(typeof(SkillGrade)))
                root.Q("shop-tabs").Add(new Button(() => Filter(grade)) { name = "tab-" + grade, text = $"{grade}   {grade.Price()}" });
            menu = root.Q("building-menu");
            tip = root.Q("skill-tip");
            feedback = root.Q<Label>("skill-feedback");
            sheet = new CharacterSheet(root);
            BindWeapons();
            inventory.ShopChanged += SetShop;
            inventory.Changed += Rebuild;
            SetShop(inventory.ShopAvailable);
            Rebuild();
        }

        public void Dispose()
        {
            UnbindWeapons();
            inventory.ShopChanged -= SetShop;
            openShop.clicked -= OpenShop;
            closeShop.clicked -= CloseShop;
            buy.clicked -= Buy;
            root.Q("shop-tabs").Clear();
            root.Q("shop-list").Clear();
            inventory.Changed -= Rebuild;
            sheet.Dispose();
            Cancel();
            items.Clear();
            slots.Clear();
        }

        private static void Show(VisualElement element, bool show) =>
            element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        public bool Contains(Vector2 cursor)
        {
            if (shopping || handle != null) return true;
            Vector2 panel = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(cursor.x, Screen.height - cursor.y));
            return Over(openShop,panel) || Over(bag, panel) || Over(slots, panel) || Over(sheet.Panel, panel);
        }

        private static bool Over(VisualElement element, Vector2 point) =>
            element.resolvedStyle.display == DisplayStyle.Flex && element.worldBound.Contains(point);

        private static VisualElement Icon(SkillId id)
        {
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("skill-icon");
            image.AddToClassList("skill-" + id);
            return image;
        }

        private static Label Text(string value, string style)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        private static void Describe(VisualElement parent, SkillId id, CharacterProgression progress = null)
        {
            var entry = id.Entry(progress);
            parent.Add(Text(entry.title, "skill-name"));
            parent.Add(Text(id.Timing(progress), "skill-time"));
            parent.Add(Text(entry.body, "skill-description"));
        }

        private void SetShop(bool available)
        {
            if (available) OpenShop(); else CloseShop();
        }

        private void OpenShop()
        {
            if (!inventory.ShopAvailable) return;
            Cancel();
            focus = null;
            closeMenu();
            shopping = true;
            Show(openShop,false);
            Show(choice,true);
            root.Q("skill-layer").BringToFront();
            choice.BringToFront();
            Filter(SkillGrade.Common);
        }

        private void CloseShop()
        {
            shopping = false;
            Show(choice,false);
            Show(openShop,inventory.ShopAvailable);
        }

        private void Filter(SkillGrade grade)
        {
            foreach (var tab in root.Q("shop-tabs").Children())
                tab.EnableInClassList("selected",tab.name == "tab-" + grade);
            var list = root.Q<ScrollView>("shop-list");
            list.Clear();
            foreach (SkillId id in Enum.GetValues(typeof(SkillId)))
            {
                if (id.Grade() != grade) continue;
                var row = new Button(() => Inspect(id)) { name = "shop-" + id };
                row.AddToClassList("rank-card");
                row.Add(Icon(id));
                row.Add(new Label(id.Entry().title));
                list.Add(row);
                if (list.contentContainer.childCount == 1) selectedSkill = id;
            }
            list.scrollOffset = Vector2.zero;
            Inspect(selectedSkill);
        }

        private void Inspect(SkillId id)
        {
            selectedSkill = id;
            foreach (var row in root.Q<ScrollView>("shop-list").contentContainer.Children())
                row.EnableInClassList("chosen",row.name == "shop-" + id);
            var info = root.Q("shop-description");
            info.Clear();
            var icon = new VisualElement();
            icon.AddToClassList("medallion");
            icon.Add(Icon(id));
            info.Add(icon);
            Describe(info,id);
            buy.text = $"Buy   {id.Grade().Price()} gold";
            root.Q<Label>("shop-result").text = "";
            RefreshPrice();
        }

        private void RefreshPrice()
        {
            buy.SetEnabled(room.Gold >= selectedSkill.Grade().Price());
            root.Q<Label>("shop-gold").text = $"{room.Gold} gold";
        }

        private void Buy()
        {
            if (!shopping || !inventory.Buy(selectedSkill)) return;
            RefreshPrice();
            int count = 0;
            foreach (var token in inventory.Items) if (token.Id == selectedSkill) count++;
            root.Q<Label>("shop-result").text = $"In inventory   {count}";
        }

        private void Rebuild()
        {
            Cancel();
            BuildSlots();
        }

        private void BuildSlots()
        {
            timers.Clear();
            tokens.Clear();
            items.Clear();
            foreach (var token in inventory.Items)
            {
                var button = Tile(token.Id, token.ReadyAt > room.Time ? () => token.ReadyAt - room.Time : null, false);
                if (token.Copy) button.Add(Text("+", "copy-mark"));
                button.RegisterCallback<PointerDownEvent>(evt => Begin(evt, button, token));
                button.RegisterCallback<PointerMoveEvent>(evt => Move(evt.position));
                button.RegisterCallback<PointerUpEvent>(evt => End(evt, token));
                button.RegisterCallback<PointerCaptureOutEvent>(_ => { if (handle == button) Cancel(); });
                tokens.Add(button, token);
                items.Add(button);
            }
            Show(bag.Q("bag-skills-title"),inventory.Items.Count != 0);
            RefreshWeaponSlot();
            learned.Clear();
            slots.Clear();
            slotCount = inspected?.Abilities.Capacity ?? 0;
            learnedCount = inspected?.Abilities.Learned.Count ?? 0;
            if (slotCount == 0) return;
            if (inspected.Abilities.Summon != SummonKind.None)
                slots.Add(Text(Title(inspected), "skill-owner"));
            var strip = new ScrollView(ScrollViewMode.Horizontal);
            strip.AddToClassList("skill-strip");
            strip.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            slots.Add(strip);
            foreach (var skill in inspected.Abilities.Learned)
            {
                var tile = Tile(skill.Id, () => skill.ReadyAt - room.Time);
                tile.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1 && inspected is Game.Logic.Characters hero && hero.SpawnVersion == version)
                    {
                        evt.StopPropagation();
                        if (inventory.Unequip(hero,skill)) Notify("Returned to inventory");
                    }
                    else if (focus != null) Report(inventory.Duplicate(focus, inspected, skill));
                });
                strip.Add(tile);
                learned.Add(tile, skill);
            }
            for (int i = learnedCount; i < slotCount; i++)
            {
                var empty = Text("+", "skill-tile");
                empty.AddToClassList("empty-skill");
                strip.Add(empty);
            }
        }

        private static string Title(BaseEntity unit) => unit switch
        {
            TownHall => "Citadel",
            Portal => "Portal",
            Enemy enemy => enemy.Controlled ? "Ally" : "Enemy",
            Game.Logic.Characters hero when hero.Abilities.Summon != SummonKind.None => hero.Abilities.Summon.ToString(),
            Game.Logic.Characters hero => hero.Progression.Name ?? "Recruit",
            _ => unit.Id
        };

        private VisualElement Tile(SkillId id, Func<double> seconds = null, bool equipped = true)
        {
            var tile = new VisualElement();
            tile.AddToClassList("skill-tile");
            tile.AddToClassList(id.Grade().ToString());
            tile.Add(Icon(id));
            if (seconds != null)
            {
                var timer = Text("", "skill-count");
                tile.Add(timer);
                timers.Add((timer, seconds));
            }
            tile.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (drag != null) return;
                tip.Clear();
                Describe(tip, id, !equipped ? null : (inspected as Game.Logic.Characters)?.Progression);
                if (equipped && inspected is Game.Logic.Characters { Progression: { Eligible: true } })
                    tip.Add(Text("Right-click to unequip", "skill-time"));
                Show(tip, true);
            });
            tile.RegisterCallback<PointerLeaveEvent>(_ => Show(tip, false));
            return tile;
        }

        private void Begin(PointerDownEvent evt, VisualElement tile, SkillToken token)
        {
            if (evt.button != 0 || handle != null) return;
            evt.StopPropagation();
            if (focus != null)
            {
                if (token == focus) { focus = null; until = 0; }
                else Report(inventory.Duplicate(focus, token));
                return;
            }
            drag = token;
            handle = tile;
            pointer = evt.pointerId;
            tile.CapturePointer(pointer);
            ghost = Icon(token.Id);
            ghost.AddToClassList("skill-ghost");
            root.Q("skill-layer").Add(ghost);
            Show(tip, false);
            Move(evt.position);
        }

        private void Move(Vector2 point)
        {
            if (ghost == null) return;
            ghost.style.left = point.x - 30;
            ghost.style.top = point.y - 30;
        }

        private void End(PointerUpEvent evt, SkillToken token)
        {
            if (drag != token || evt.pointerId != pointer) return;
            Vector2 p = evt.position;
            Cancel();
            if (token.Id == SkillId.FocusRune)
            {
                foreach (var pair in tokens)
                    if (pair.Value != token && Over(pair.Key, p) && Over(bag, p))
                    {
                        Report(inventory.Duplicate(token, pair.Value));
                        return;
                    }
                foreach (var pair in learned)
                    if (Over(pair.Key, p) && Over(slots, p))
                    {
                        Report(inventory.Duplicate(token, inspected, pair.Value));
                        return;
                    }
                focus = token;
                Notify("Select a skill in your bag or on a unit.   Esc to cancel");
                return;
            }
            if (Over(bag, p) || Over(weaponSlot,p) && SelectedHero != null) return;
            var screen = new Vector2(p.x / root.worldBound.width * Screen.width,
                (1 - p.y / root.worldBound.height) * Screen.height);
            var target = Over(slots, p) || Over(sheet.Panel, p) ? inspected : input?.PickSkillTarget(screen);
            var result = inventory.Apply(token, target);
            if (result == SkillResult.Success)
                Notify(token.Id.Entry().title + "   /   " + Title(target));
            else Report(result);
        }

        private void Cancel()
        {
            var capture = handle;
            handle = null;
            drag = null;
            if (capture != null && capture.HasPointerCapture(pointer)) capture.ReleasePointer(pointer);
            ghost?.RemoveFromHierarchy();
            ghost = null;
            Show(tip, false);
        }

        private void Report(SkillResult result)
        {
            if (result == SkillResult.Success) focus = null;
            Notify(result switch
            {
                SkillResult.Success => "A copy was added to your inventory",
                SkillResult.Full => "No free slots. Right-click an equipped skill to remove it.",
                SkillResult.SelectSkill => "Choose a learnable skill to copy",
                _ => "No valid target. Drag onto a unit or its skill bar."
            });
        }

        private void Notify(string message)
        {
            feedback.text = message;
            until = Time.unscaledTime + 3;
        }

        internal void Refresh()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Cancel();
                focus = null;
                until = 0;
            }
            if (shopping)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseShop();
                else RefreshPrice();
                return;
            }

            BaseEntity current = input != null && input.Selected.Count == 1 ? input.Selected[0]?.Entity : null;
            if (current?.IsAlive != true) current = null;
            if (handle == null && (current != inspected || (current != null &&
                (version != current.SpawnVersion || slotCount != current.Abilities.Capacity ||
                 learnedCount != current.Abilities.Learned.Count))))
            {
                inspected = current;
                version = current?.SpawnVersion ?? 0;
                Show(tip, false);
                BuildSlots();
            }
            Show(bag, (inventory.Items.Count > 0 || weaponItems.childCount > 0) && menu.resolvedStyle.display == DisplayStyle.None);
            Show(slots, slotCount > 0);
            sheet.Refresh(inspected as Game.Logic.Characters);
            Show(feedback, until > Time.unscaledTime || focus != null);
            foreach (var pair in tokens) pair.Key.EnableInClassList("copying", pair.Value == focus);
            foreach (var timer in timers)
            {
                int seconds = Mathf.CeilToInt((float)timer.seconds());
                Show(timer.label, seconds > 0);
                if (seconds > 0) timer.label.text = seconds.ToString();
            }
        }
    }
}
