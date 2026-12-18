using System.Collections.Generic;
using Game.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.View
{
    // A preview has neither a collider nor a logical entity. Only confirmation spends gold.
    internal sealed class FarmPlacement : System.IDisposable
    {
        private readonly SimulationGrid grid;
        private readonly GameHUD hud;
        private readonly List<Bounds> scenery = new();
        private readonly Material paint;
        private readonly Mesh mesh;
        private readonly MaterialPropertyBlock tint = new();
        private TownHall hall;
        private MeshRenderer preview;
        private bool? lastValid;

        internal bool Active => preview != null;

        internal FarmPlacement(SimulationGrid grid, GameHUD hud)
        {
            this.grid = grid;
            this.hud = hud;
            mesh = FarmGame.MakeMesh();
            paint = new Material(Resources.Load<Shader>("FarmPaint"));
            foreach (var group in new[] { "Level/Rocks", "Level/Road" })
            {
                var root = GameObject.Find(group);
                if (!root) continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.bounds.max.y > grid.Origin.y - .1f) scenery.Add(renderer.bounds);
            }
        }

        internal void Begin(TownHall source)
        {
            Cancel();
            if (source == null || !source.IsAlive || source.Room != grid.Core.Room || source.Room.Gold < Farm.Price)
                return;
            hall = source;
            var model = new GameObject("Farm preview");
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            preview = model.AddComponent<MeshRenderer>();
            preview.sharedMaterial = paint;
            preview.enabled = false;
            lastValid = null;
            hud.FarmHint($"Farm   /   {Farm.Price} gold   /   +{Farm.Income} every {Farm.Interval}s   /   Esc to cancel");
        }

        internal void Aim(Ray ray, bool overUI, bool confirm)
        {
            if (!Active) return;
            if (!hall.IsAlive || hall.Room.Gold < Farm.Price) { Cancel(); return; }
            var ground = new Plane(Vector3.up, grid.Origin);
            if (overUI || !ground.Raycast(ray, out float distance))
            {
                preview.enabled = false;
                return;
            }
            var point = ray.GetPoint(distance);
            var cell = grid.ToCell(point);
            point = grid.ToPoint(cell);
            preview.transform.position = point;
            preview.enabled = true;
            bool valid = hall.CanBuildFarm(cell) && ClearOfScenery(point);
            if (lastValid != valid)
            {
                lastValid = valid;
                tint.SetColor("_Tint", valid ? new Color(.28f,1,.25f,.44f) : new Color(1,.07f,.02f,.75f));
                preview.SetPropertyBlock(tint);
                hud.FarmHint(valid
                    ? $"Place farm   /   {Farm.Price} gold   /   +{Farm.Income} every {Farm.Interval}s   /   Esc to cancel"
                    : "Blocked   /   Choose open ground away from roads   /   Esc to cancel");
            }
            if (!confirm || !valid) return;
            var farm = hall.BuildFarm(cell);
            if (farm == null) return;
            preview.SetPropertyBlock(null);
            preview.gameObject.AddComponent<FarmGame>().Bind(farm);
            preview = null;
            hall = null;
            hud.FarmHint(null);
        }

        private bool ClearOfScenery(Vector3 point)
        {
            var plot = new Bounds(point + Vector3.up, new Vector3(Farm.Size, 2.2f, Farm.Size));
            foreach (Bounds bounds in scenery)
                if (bounds.Intersects(plot)) return false;
            return true;
        }

        internal void Cancel()
        {
            if (!Active) return;
            Object.Destroy(preview.gameObject);
            preview = null;
            hall = null;
            if (hud) hud.FarmHint(null);
        }

        public void Dispose()
        {
            Cancel();
            Object.Destroy(mesh);
            Object.Destroy(paint);
        }
    }
}
