using UnityEngine;
using UnityEngine.UIElements;
using Game.Logic;
using Object = UnityEngine.Object;
using static System.FormattableString;

namespace Game.View
{
    internal sealed class BuildingMenu
    {
        private readonly VisualElement panel;
        private readonly ScrollView roster;
        private readonly Label title, subtitle, status;
        private readonly VisualElement stats;
        private readonly Button hire, close;
        private readonly VisualElement armory;
        private readonly Button[] weapons = new Button[4];
        private readonly Button build, sell, upgrade;
        private readonly VisualElement actions, farmDetails;
        private readonly Label farmNext;
        private readonly System.Action<TownHall> startFarm;
        private Farm farm;
        private readonly Image preview;
        private readonly Transform anchor;
        private GameObject model;
        private BuildingGame building;
        private int selected;

        public BuildingMenu(VisualElement root, Camera camera, Transform anchor, System.Action<TownHall> startFarm = null)
        {
            this.startFarm = startFarm;
            this.anchor = anchor;
            panel = root.Q("building-menu");
            title = panel.Q<Label>("building-title");
            subtitle = panel.Q<Label>("roster-title");
            roster = panel.Q<ScrollView>("roster");
            stats = panel.Q("unit-stats");
            status = panel.Q<Label>("building-status");
            preview = panel.Q<Image>("unit-preview");
            preview.image = camera != null ? camera.targetTexture : null;
            hire = panel.Q<Button>("hire");
            armory = panel.Q("armory");
            foreach (WeaponType type in System.Enum.GetValues(typeof(WeaponType)))
            {
                if (type == WeaponType.None) continue;
                var button = new Button(() => BuyWeapon(type)) { name = "buy-" + type };
                button.AddToClassList("armory-item");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("weapon-icon");
                icon.AddToClassList("weapon-" + type);
                button.Add(icon);
                button.Add(new Label(type.ToString()));
                button.Add(new Label(Invariant($"{type.Reach():0.#} m")));
                button.Add(new Label($"{type.Price()} gold"));
                weapons[(int)type] = button;
                armory.Add(button);
            }
            actions = panel.Q("town-actions");
            farmDetails = panel.Q("farm-details");
            farmNext = panel.Q<Label>("farm-next");
            build = panel.Q<Button>("build-farm");
            sell = panel.Q<Button>("sell-farm");
            build.text = $"Farm  {Farm.Price}";
            upgrade = panel.Q<Button>("upgrade-farm");
            upgrade.clicked += Upgrade;
            build.clicked += Build;
            sell.clicked += Sell;
            close = panel.Q<Button>("close-menu");
            hire.clicked += Hire;
            close.clicked += Close;
        }

        public bool Contains(Vector2 screen)
        {
            if ((building == null && farm == null) || panel.panel == null)
                return false;
            screen.y = Screen.height - screen.y;
            return panel.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(panel.panel, screen));
        }

        public void Open(BuildingGame target)
        {
            Close();
            if (target == null || !target.CanOpen)
                return;

            building = target;
            roster.style.display = DisplayStyle.Flex;
            farmDetails.style.display = DisplayStyle.None;
            armory.style.display = target is TownHallGame ? DisplayStyle.Flex : DisplayStyle.None;
            actions.style.display = target is TownHallGame ? DisplayStyle.Flex : DisplayStyle.None;
            panel.EnableInClassList("portal", target is PortalsGame);
            panel.style.display = DisplayStyle.Flex;
            if (target is PortalsGame gate)
            {
                title.text = "Portal";
                hire.style.display = DisplayStyle.None;
                gate.Portal.QueueChanged += RefreshQueue;
                RefreshQueue();
            }
            else
            {
                title.text = "Citadel";
                subtitle.text = "Recruitment and weapons";
                hire.style.display = DisplayStyle.Flex;
                AddRow(0);
                Select(0);
            }
        }

        public void OpenFarm(Farm target)
        {
            Close();
            if (target == null || !target.IsAlive) return;
            farm = target;
            armory.style.display = DisplayStyle.None;
            panel.RemoveFromClassList("portal");
            panel.style.display = DisplayStyle.Flex;
            preview.style.display = stats.style.display = roster.style.display = actions.style.display = DisplayStyle.None;
            farmDetails.style.display = DisplayStyle.Flex;
            title.text = "Farm";
            subtitle.text = $"+{Farm.Income} gold every {Farm.Interval} seconds";
            ShowStatus(string.Empty);
            RefreshEconomy();
        }

        public void RefreshEconomy()
        {
            if (farm != null)
            {
                if (!farm.IsAlive) { Close(); return; }
                title.text = $"Farm   /   Lv {farm.Level}";
                subtitle.text = $"+{farm.Yield} gold every {Farm.Interval} seconds";
                upgrade.text = $"Upgrade   {farm.UpgradePrice} gold";
                upgrade.SetEnabled(farm.CanUpgrade);
                sell.text = $"Sell for {farm.SaleValue} gold";
                farmNext.text = $"Next harvest in {Mathf.CeilToInt((float)farm.SecondsLeft)} s";
            }
            else if (building is TownHallGame hall && selected >= 0)
            {
                var gold = hall.TownHall.Room.Gold;
                int price = TownHall.HirePrice;
                for (int i=1;i<weapons.Length;i++) weapons[i].SetEnabled(gold >= ((WeaponType)i).Price());
                hire.SetEnabled(gold >= price);
                build.SetEnabled(gold >= Farm.Price);
            }
        }

        private void Build()
        {
            if (building is not TownHallGame hall || !hall.CanOpen || startFarm == null) return;
            Close();
            startFarm(hall.TownHall);
        }

        private void Upgrade()
        {
            if (farm != null && farm.Upgrade()) RefreshEconomy();
        }

        private void Sell()
        {
            if (farm != null && farm.Sell()) Close();
        }

        private void RefreshQueue()
        {
            var gate = (PortalsGame)building;
            var portal = gate.Portal;
            subtitle.text = $"Wave {portal.PlannedWave}   ·   Energy {portal.Energy}";
            ShowStatus(Invariant($"{portal.Pending} enemies   ·   One pack every {portal.IntervalSeconds:0.##} s"));
            roster.Clear();
            int first = -1;
            for (int i = portal.NextPack; i < portal.Packs.Count; i++)
            {
                var pack = portal.Packs[i];
                var heading = new Label($"Pack {i + 1}   ·   {pack.Cost} energy");
                heading.AddToClassList("pack-heading");
                roster.Add(heading);
                for (int j = pack.Released; j < pack.Members.Count; j++)
                {
                    var member = pack.Members[j];
                    if (first < 0) first = member.TypeIndex;
                    AddRow(member.TypeIndex, member);
                }
            }
            if (first < 0)
                roster.Add(new Label("Queue empty"));
            Select(selected >= 0 && portal.Remaining[selected] > 0 ? selected : first);
        }

        private void AddRow(int index, Game.Logic.EnemyPack.Member member = null)
        {
            UnitDefinition unit = building.Units[index];
            var row = new Button(() => Select(index)) { userData = index };
            row.AddToClassList("unit-row");
            var icon = new Image { image = unit.icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("unit-icon");
            if (unit.icon == null)
                icon.AddToClassList("unit-fallback");
            row.Add(icon);
            var name = new Label(unit.title) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("unit-name");
            row.Add(name);
            if (building is TownHallGame)
                row.Add(new Label($"{TownHall.HirePrice} gold") { pickingMode = PickingMode.Ignore });
            if (member != null)
                foreach (var id in member.Skills)
                {
                    var badge = new VisualElement { tooltip = id.Entry().title };
                    badge.AddToClassList("pack-skill");
                    badge.AddToClassList("skill-" + id);
                    row.Add(badge);
                }
            var marker = new VisualElement { pickingMode = PickingMode.Ignore };
            marker.AddToClassList("marker");
            row.Add(marker);
            roster.Add(row);
        }

        private void Select(int index)
        {
            foreach (VisualElement row in roster.Children())
                row.EnableInClassList("selected", row.userData is int id && id == index);

            if (index != selected)
                ClearModel();
            selected = index;
            bool show = index >= 0 && anchor != null && preview.image != null;
            preview.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            stats.style.display = index < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (index < 0)
                return;

            var unit = building.Units[index];
            var values = building is PortalsGame gate ? gate.Portal.PlannedStats(index) : unit.Stats;
            stats.Q<Label>("stat-health").text = values.MaxHealth.ToString();
            stats.Q<Label>("stat-damage").text = values.Damage.ToString();
            stats.Q<Label>("stat-speed").text = Invariant($"{values.MoveSpeed:0.##}");
            stats.Q<Label>("stat-rate").text = Invariant($"{values.AttackSpeed:0.##}");
            stats.Q<Label>("stat-aggro").text = Invariant($"{values.AggroRadius:0.##} m");
            stats.Q<Label>("stat-reach").text = Invariant($"{values.InteractionRadius:0.##} m");
            if (building is PortalsGame)
            {
                stats.Q<Label>("stat-cost").text = $"Energy {unit.energyCost}";
                stats.Q<Label>("stat-hall").text = $"Citadel damage {values.TownHallDamage}";
            }
            else
            {
                stats.Q<Label>("stat-life").text = $"Life steal {unit.lifeSteal * 100:0}%";
                hire.text = $"Recruit  {TownHall.HirePrice}";
                RefreshEconomy();
                stats.Q<Label>("stat-reach").text = "None";
                ShowStatus("Equip a weapon to attack");
            }

            if (show && model == null)
            {
                model = building.CreateModel(index, anchor.position, anchor.rotation, anchor);
                foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = anchor.gameObject.layer;
            }
        }

        private void BuyWeapon(WeaponType type)
        {
            if (building is not TownHallGame hall || !hall.CanOpen) return;
            ShowStatus(hall.TownHall.BuyWeapon(type) ? $"{type} added to inventory" : "Not enough gold");
            RefreshEconomy();
        }

        private void Hire()
        {
            if (building is not TownHallGame hall || !hall.CanOpen) return;
            if (hall.TownHall.Room.Gold < TownHall.HirePrice)
                ShowStatus("Not enough gold");
            else ShowStatus(hall.Hire() != null ? "Unit recruited" : "No room for another unit");
            RefreshEconomy();
        }

        private void ShowStatus(string text)
        {
            status.text = text;
            status.style.display = text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ClearModel()
        {
            if (model == null)
                return;
            model.SetActive(false);
            Object.Destroy(model);
            model = null;
        }

        public void Close()
        {
            if (building is PortalsGame gate)
                gate.Portal.QueueChanged -= RefreshQueue;
            building = null;
            farm = null;
            selected = -1;
            ClearModel();
            roster.Clear();
            panel.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            Close();
            armory.Clear();
            hire.clicked -= Hire;
            build.clicked -= Build;
            sell.clicked -= Sell;
            upgrade.clicked -= Upgrade;
            close.clicked -= Close;
        }
    }
}
