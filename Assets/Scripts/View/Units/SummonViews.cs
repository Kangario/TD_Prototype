using System;
using System.Collections.Generic;
using Game.Logic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.View
{
    internal sealed class SummonViews : IDisposable
    {
        private readonly SimulationGrid grid;
        private readonly SimulationInput input;
        private readonly Dictionary<BaseEntity, SimulationUnit> views = new();
        private readonly Dictionary<Portal, BuildingGame> portals = new();
        private readonly Material wood, metal, ghost, slime, eyes;

        internal SummonViews(SimulationGrid grid, SimulationInput input)
        {
            this.grid = grid;
            this.input = input;
            grid.Core.Room.Effects.Summoned += Create;
            grid.Core.Room.Effects.Resurrected += Raise;
            grid.Core.Room.Effects.SlimeSpawned += ShowSlime;
            grid.Core.Room.Effects.WallBuilt += ShowWall;
            var shader = Resources.Load<Shader>("SkillProjection");
            wood = new Material(shader) { color = new Color(.53f, .28f, .12f) };
            metal = new Material(shader) { color = new Color(.87f, .74f, .51f) };
            ghost = new Material(shader) { color = new Color(.45f, .94f, .87f, .45f) };
            slime = new Material(shader) { color = new Color(.55f, .94f, .25f, .9f) };
            eyes = new Material(shader) { color = new Color(.16f, .1f, .08f) };
        }

        public void Dispose()
        {
            grid.Core.Room.Effects.Summoned -= Create;
            grid.Core.Room.Effects.Resurrected -= Raise;
            grid.Core.Room.Effects.SlimeSpawned -= ShowSlime;
            grid.Core.Room.Effects.WallBuilt -= ShowWall;
            Object.Destroy(slime);
            Object.Destroy(eyes);
            Object.Destroy(wood);
            Object.Destroy(metal);
            Object.Destroy(ghost);
        }

        internal SimulationUnit Find(BaseEntity entity) =>
            views.TryGetValue(entity, out var view) && view && view.Entity == entity ? view : null;

        internal void Register(SimulationUnit view)
        {
            views[view.Entity] = view;
            if (view.Source && view.Source.Entity is Portal gate) portals[gate] = view.Source;
            view.Projection = ghost;
        }

        private void Create(BaseEntity source, Game.Logic.Characters summon)
        {
            views.TryGetValue(source, out var model);
            Spawn(summon, model ? model.Source : null, model ? model.ModelIndex : 0,
                model ? model.transform.rotation : Quaternion.identity);
        }

        private void Raise(Portal gate, int index, Game.Logic.Characters unit)
        {
            Spawn(unit, gate != null && portals.TryGetValue(gate, out var portal) ? portal : null, index, Quaternion.identity);
        }

        private void Spawn(Game.Logic.Characters summon, BuildingGame building, int index, Quaternion facing)
        {
            Vector3 point = grid.ToPoint(summon.Position);
            GameObject instance;
            if (summon.Abilities.Summon == SummonKind.Ballista)
                instance = Ballista(point);
            else if (building)
                instance = building.CreateModel(index, point, facing);
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                instance.transform.position = point;
                Object.Destroy(instance.GetComponent<Collider>());
            }
            instance.name = summon.Id;
            if (!instance.TryGetComponent(out SimulationUnit unit)) unit = instance.AddComponent<SimulationUnit>();
            unit.Source = building;
            unit.ModelIndex = index;
            unit.BindSpawned(summon, grid);
            Register(unit);
            input?.Register(unit);
        }

        private static Transform Part(Transform parent, PrimitiveType primitive, Vector3 position,
            Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(primitive);
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        private void ShowSlime(MobileEntity summon)
        {
            var body = new GameObject(summon.Id);
            body.transform.position = grid.ToPoint(summon.Position);
            if (summon is Enemy)
            {
                var hitbox = body.AddComponent<SphereCollider>();
                hitbox.center = Vector3.up * .32f;
                hitbox.radius = .45f;
            }
            if (summon.Abilities.Summon != SummonKind.Slime)
            {
                Color tint = summon.Abilities.Summon switch
                {
                    SummonKind.Fire => new Color(1,.26f,.04f),
                    SummonKind.Earth => new Color(.66f,.42f,.18f),
                    SummonKind.Water => new Color(.1f,.55f,1f),
                    _ => new Color(.7f,1,1)
                };
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color",tint);
                for (int i=0;i<3;i++)
                {
                    var crystal = Part(body.transform,PrimitiveType.Cube,Vector3.up * (.4f + .47f*i),
                        Vector3.one * (.42f + .13f*i),ghost);
                    crystal.localRotation = Quaternion.Euler(35,45,45);
                    crystal.GetComponent<Renderer>().SetPropertyBlock(block);
                }
                if (summon is Enemy) body.GetComponent<SphereCollider>().center = Vector3.up;
            }
            else
            {
                Part(body.transform, PrimitiveType.Sphere, Vector3.up * .32f, new Vector3(.94f,.7f,.91f), slime);
                for (int side = -1; side <= 1; side += 2)
                    Part(body.transform, PrimitiveType.Sphere, new Vector3(side * .15f,.46f,.39f),
                        new Vector3(.09f,.15f,.07f), eyes);
            }
            var unit = body.AddComponent<SimulationUnit>();
            unit.BindSpawned(summon, grid);
            Register(unit);
            input?.Register(unit);
        }

        private void ShowWall(Barricade wall)
        {
            var frame = new GameObject(wall.Id);
            frame.transform.position = grid.ToPoint(wall.Position);
            if (wall.AcrossX) frame.transform.rotation = Quaternion.Euler(0,90,0);
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * .2f;
                Part(frame.transform, PrimitiveType.Cube, new Vector3(x,.55f,0),
                    new Vector3(.18f,1.1f,.28f), wood);
                Part(frame.transform, PrimitiveType.Cube, new Vector3(x,1.1f,0),
                    new Vector3(.13f,.13f,.28f), metal).localRotation = Quaternion.Euler(0,0,45);
            }
            Part(frame.transform, PrimitiveType.Cube, Vector3.up * .55f,
                new Vector3(1.06f,.13f,.32f), metal).localRotation = Quaternion.Euler(0,0,22);
            wall.Combat.Died += () => Object.Destroy(frame);
        }

        private GameObject Ballista(Vector3 position)
        {
            var frame = new GameObject("Ballista");
            frame.transform.position = position;
            void Beam(Vector3 from, Vector3 to, float width, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(part.GetComponent<Collider>());
                part.transform.SetParent(frame.transform, false);
                part.transform.localPosition = (from + to) * .5f;
                part.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, to - from);
                part.transform.localScale = new Vector3(width, width, (to - from).magnitude);
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Beam(new Vector3(.42f * side, 0, .4f), Vector3.up, .14f, wood);
                Beam(new Vector3(.42f * side, 0, -.4f), Vector3.up, .14f, wood);
                var tip = new Vector3(.88f * side, 1.13f, -.18f);
                Beam(new Vector3(0, 1.13f, .35f), tip, .12f, wood);
                Beam(tip, new Vector3(0, 1.14f, -.71f), .025f, metal);
                Beam(new Vector3(.09f * side, 1.17f, .65f), new Vector3(0, 1.17f, .9f), .06f, metal);
            }
            Beam(new Vector3(0, 1, -.75f), new Vector3(0, 1, .65f), .23f, wood);
            Beam(new Vector3(0, 1.17f, -.7f), new Vector3(0, 1.17f, .85f), .06f, metal);
            return frame;
        }
    }
}
