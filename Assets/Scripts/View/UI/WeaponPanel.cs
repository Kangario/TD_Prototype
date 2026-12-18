using System;
using Game.Logic;
using UnityEngine;
using UnityEngine.UIElements;
using Hero = Game.Logic.Characters;

namespace Game.View
{
    internal sealed partial class SkillPanel
    {
        private VisualElement weaponItems, equippedIcon;
        private Button weaponSlot;
        private Label equippedName;
        private Vector2 grabPoint;
        private Hero SelectedHero => inspected is Hero hero && hero.SpawnVersion == version &&
            hero.Progression.Eligible ? hero : null;

        private void BindWeapons()
        {
            weaponItems = bag.Q("weapon-items");
            weaponSlot = root.Q<Button>("weapon-slot");
            equippedIcon = weaponSlot.Q("equipped-icon");
            equippedName = weaponSlot.Q<Label>("equipped-name");
            weaponSlot.clicked += Unequip;
            weaponSlot.RegisterCallback<PointerDownEvent>(OnWeaponDown);
            room.Weapons.Changed += RefreshWeapons;
            RefreshWeapons();
        }

        private void UnbindWeapons()
        {
            room.Weapons.Changed -= RefreshWeapons;
            weaponSlot.clicked -= Unequip;
            weaponSlot.UnregisterCallback<PointerDownEvent>(OnWeaponDown);
            weaponItems.Clear();
        }

        private void OnWeaponDown(PointerDownEvent evt)
        {
            if (evt.button == 1) Unequip();
        }

        private void Unequip()
        {
            if (room.Weapons.Equip(SelectedHero,WeaponType.None)) Notify("Weapon returned to inventory");
        }

        private void RefreshWeapons()
        {
            weaponItems.Clear();
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                int count = room.Weapons.Count(type);
                if (count == 0) continue;
                if (weaponItems.childCount == 0) weaponItems.Add(Text("Weapons","weapon-heading"));
                var tile = new VisualElement
                {
                    name = "inventory-" + type,
                    tooltip = "Click to equip on the selected recruit or drag onto a recruit"
                };
                tile.AddToClassList("weapon-item");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("weapon-icon");
                icon.AddToClassList("weapon-" + type);
                tile.Add(icon);
                tile.Add(Text($"{type} ×{count}","weapon-caption"));
                tile.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0 || handle != null) return;
                    evt.StopPropagation();
                    focus = null;
                    handle = tile;
                    pointer = evt.pointerId;
                    grabPoint = evt.position;
                    tile.CapturePointer(pointer);
                });
                tile.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (handle != tile || evt.pointerId != pointer || Vector2.Distance(evt.position,grabPoint) < 5) return;
                    if (ghost == null)
                    {
                        ghost = new VisualElement { pickingMode = PickingMode.Ignore };
                        ghost.AddToClassList("weapon-" + type);
                        ghost.AddToClassList("skill-ghost");
                        root.Q("skill-layer").Add(ghost);
                    }
                    Move(evt.position);
                });
                tile.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (handle != tile || evt.pointerId != pointer) return;
                    Vector2 point = evt.position;
                    bool click = Vector2.Distance(point,grabPoint) < 5;
                    Cancel();
                    Hero target = SelectedHero;
                    if (!click && !Over(sheet.Panel,point) && !Over(slots,point))
                    {
                        if (Over(bag,point)) return;
                        var screen = new Vector2(point.x / root.worldBound.width * Screen.width,
                            (1 - point.y / root.worldBound.height) * Screen.height);
                        target = input?.PickSkillTarget(screen) as Hero;
                    }
                    if (room.Weapons.Equip(target,type)) Notify(type + " equipped");
                    else Notify(target != null && target.Weapon == type ? "Already equipped" : "Select a recruit or drag onto one");
                });
                tile.RegisterCallback<PointerCaptureOutEvent>(_ => { if (handle == tile) Cancel(); });
                weaponItems.Add(tile);
            }
            RefreshWeaponSlot();
        }

        private void RefreshWeaponSlot()
        {
            var hero = SelectedHero;
            if (hero == null) return;
            var type = hero.Weapon;
            equippedIcon.ClearClassList();
            equippedIcon.AddToClassList("weapon-icon");
            equippedIcon.AddToClassList("weapon-" + type);
            Show(equippedIcon,type != WeaponType.None);
            equippedName.text = type == WeaponType.None ? "Weapon   /   Unarmed" :
                FormattableString.Invariant($"{type}   /   {hero.InteractionRadius:0.##} m   /   Remove");
        }
    }
}
