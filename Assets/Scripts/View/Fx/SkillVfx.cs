using System.Collections.Generic;
using Game.Logic;
using UnityEngine;

namespace Game.View
{
    [DefaultExecutionOrder(100)] // Follow units after their LateUpdate and the Animator evaluation.
    [DisallowMultipleComponent]
    public sealed class SkillVfx : MonoBehaviour
    {
        private const float FadeTime = 2.5f;
        private const int SpiritKey = 1000, StunKey = 2000, BlessKey = 2001, SlowKey = 2002, ControlKey = 2003,
            ShieldKey = 2004, MarkKey = 2005, AimKey = 2006, WallKey = 2007, ImageKey = 2010;

        private sealed class Live
        {
            public GameObject go;
            public ParticleSystem[] systems;
            public int frame;
        }

        private sealed class ShotView
        {
            public GameObject model;
            public Vector3 origin;
            public Live trail;
            public bool released;
            public int frame;
        }

        private SkillVfxLibrary library;
        private Room room;
        private SimulationGrid grid;
        private SimulationInput input;

        private readonly Dictionary<LearnedSkill, (int count, int frame)> casts = new();
        private readonly Dictionary<(BaseEntity, int), Live> persistent = new();
        private readonly Dictionary<SkillProjectile, ShotView> shots = new();
        private readonly HashSet<(Cell, Cell, double)> arcs = new();
        private readonly Dictionary<SimulationUnit, Live> selected = new();
        private readonly List<(Live live, float stopAt)> oneShots = new();
        private SummonViews units;
        private readonly List<object> stale = new();
        private Transform container;
        private int frame;

        internal static void Attach(GameObject root, SimulationGrid grid, SimulationInput input, SummonViews units)
        {
            var library = Resources.Load<SkillVfxLibrary>(SkillVfxLibrary.ResourceName);
            if (!library) return;
            var vfx = root.AddComponent<SkillVfx>();
            vfx.library = library;
            vfx.room = grid.Core.Room;
            vfx.grid = grid;
            vfx.input = input;
            vfx.units = units;
            vfx.container = new GameObject("Skill VFX").transform;
            vfx.room.Effects.Impact += vfx.OnImpact;
            vfx.room.Effects.WoundTick += vfx.OnWound;
        }

        private void LateUpdate()
        {
            if (room == null) return;
            frame++;
            double now = room.Time;

            foreach (var entity in room.Entities)
            {
                if (!entity.IsAlive) continue;
                var book = entity.Abilities;
                foreach (var skill in book.Learned)
                {
                    Cast(entity, skill);
                    if (skill.ActiveUntil <= now || !library.TryGet(skill.Id, out var entry)) continue;
                    if (entry.loop.Valid)
                        Keep((entity, (int)skill.Id), entry.loop, entry.loopAt == VfxPlace.Center ? Ground(skill.Center) : Feet(entity));
                    if (skill.Id == SkillId.SpiritGuardians && library.spirit.Valid)
                        for (int i = 0; i < 3; i++)
                        {
                            float angle = (float)SkillEffects.SpiritAngle(grid.Core.PresentationTime, i);
                            var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (float)SkillEffects.SpiritOrbit;
                            Keep((entity, SpiritKey + i), library.spirit, Feet(entity) + offset);
                        }
                }

                var status = book.Status;
                if (status.Stunned) Keep((entity, StunKey), library.stun, Feet(entity) + Vector3.up * Height(entity));
                if (book.Blessed) Keep((entity, BlessKey), library.blessed, Feet(entity));
                if (book.MoveFactor < 1 && !status.Busy) Keep((entity, SlowKey), library.slowed, Feet(entity));
                if (book.ShieldHP > 0) Keep((entity, ShieldKey), library.shield, Feet(entity));
                if (book.Has(SkillId.HuntersMark))
                    Keep((entity, MarkKey), library.mark, Feet(entity) + Vector3.up * Height(entity));
                if (status.AimTarget is BaseEntity target) Keep((entity, AimKey), library.aim, Feet(target));
                for (int i = 0; i < book.Images; i++)
                    Keep((entity, ImageKey + i), library.image, Feet(entity) + Vector3.right * (i == 0 ? -.8f : .8f));
                if (entity is Barricade wall)
                    Keep((entity, WallKey), wall.Hostile ? library.enemyWall : library.friendlyWall, Feet(entity));
                if (entity is Enemy { Controlled: true }) Keep((entity, ControlKey), library.controlled, Feet(entity));
            }

            Projectiles();
            Arcs();
            Selection();
            Sweep();
        }

        // ---------- навыки

        private void Cast(BaseEntity entity, LearnedSkill skill)
        {
            casts.TryGetValue(skill, out var seen);
            casts[skill] = (skill.CastCount, frame);
            if (seen.count == skill.CastCount) return;
            if (!library.TryGet(skill.Id, out var entry) || !entry.cast.Valid) return;
            if (skill.Id is SkillId.Heal or SkillId.Blessing or SkillId.Inspiration or SkillId.Haste)
                units.Find(entity)?.PlaySupport();
            var live = Spawn(entry.cast, entry.castAt == VfxPlace.Center ? Ground(skill.Center) : Feet(entity));
            oneShots.Add((live, Time.time + library.castTime));
        }

        private Vector3 Chest(BaseEntity entity) => Feet(entity) + Vector3.up * (Height(entity) * .56f);

        private void OnImpact(BaseEntity victim, bool holy) =>
            Burst(holy ? library.holyHit : library.physicalHit, Chest(victim));

        private void OnWound(BaseEntity victim, SkillId id) =>
            Burst(id == SkillId.Poison ? library.poison : library.bleed, Chest(victim));

        private void Burst(SkillVfxLibrary.Effect effect, Vector3 point)
        {
            if (effect.Valid) oneShots.Add((Spawn(effect, point), Time.time + .36f));
        }

        private void Projectiles()
        {
            double now = grid.Core.PresentationTime;
            foreach (var shot in room.Effects.Projectiles)
            {
                var model = shot.Holy ? library.orb : library.arrow;
                if (!model.Valid) continue;
                var shooter = units.Find(shot.Source);
                double remaining = shot.ReleaseAt - now;
                shots.TryGetValue(shot, out var live);
                if (remaining > 0)
                {
                    if (remaining > .23 || !shot.FirstInVolley || shot.Holy || !shooter ||
                        !shooter.DrawArrow(out var nock, out var grip)) continue;
                    if (live == null) shots[shot] = live = CreateShot(model);
                    live.frame = frame;
                    Vector3 shaft = grip - nock;
                    if (shaft.sqrMagnitude > .001f)
                    {
                        var arrow = live.model.transform;
                        Vector3 aim = Chest(shot.Target) - grip;
                        float settle = Mathf.SmoothStep(0, 1, 1 - (float)remaining / .12f);
                        Vector3 forward = Vector3.Slerp(shaft.normalized, aim.normalized, settle);
                        arrow.rotation = Quaternion.LookRotation(forward);
                        arrow.position = grip - forward * (.4f * model.scale);
                    }
                    continue;
                }
                if (live == null) shots[shot] = live = CreateShot(model);
                live.frame = frame;
                if (!live.released)
                {
                    live.released = true;
                    live.origin = shooter ? shooter.Muzzle(shot.Holy) : Chest(shot.Source);
                    if (shot.Holy && library.orbTrail.Valid) live.trail = OrbTrail(live.origin);
                }

                // Interpolate the remaining tick in world space. Fade the weapon offset out by impact.
                Vector3 target = Chest(shot.Target);
                Vector3 at = grid.ToPoint(default) + new Vector3((float)shot.X, 0, (float)shot.Y) * grid.CellSize;
                Vector3 delta = target - at;
                delta.y = 0;
                float ahead = (float)(now - System.Math.Max(room.Time, shot.ReleaseAt)) * (float)SkillProjectile.Speed;
                float distance = delta.magnitude;
                float fraction = Mathf.Clamp01((distance - ahead) / Mathf.Max(.001f, distance + (float)shot.Travelled * grid.CellSize));
                Vector3 direction = target - live.origin;
                Vector3 point = Vector3.Lerp(target, live.origin, fraction);
                // The arrow pivot is halfway down the shaft. Keep the tip at the leading edge.
                if (!shot.Holy) point -= direction.normalized * (.4f * model.scale);
                var t = live.model.transform;
                t.position = point;
                if (live.trail != null) live.trail.go.transform.position = point;
                if (direction.sqrMagnitude > .001f) t.rotation = Quaternion.LookRotation(direction);
            }

            stale.Clear();
            foreach (var pair in shots)
                if (pair.Value.frame != frame) stale.Add(pair.Key);
            foreach (SkillProjectile shot in stale)
            {
                var live = shots[shot];
                shots.Remove(shot);
                if (live.trail != null) Stop(live.trail);
                Destroy(live.model);
            }
        }

        private ShotView CreateShot(SkillVfxLibrary.Effect model)
        {
            var instance = Instantiate(model.prefab, container);
            instance.transform.localScale *= model.scale;
            return new ShotView { model = instance };
        }

        private Live OrbTrail(Vector3 origin)
        {
            var trail = Spawn(library.orbTrail, origin);
            foreach (var system in trail.systems)
            {
                var main = system.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.09f, .22f);
                var emission = system.emission;
                emission.rateOverTime = 72;
            }
            return trail;
        }

        private void Arcs()
        {
            var list = room.Effects.Arcs;
            if (list.Count == 0)
            {
                arcs.Clear();
                return;
            }
            arcs.RemoveWhere(arc => arc.Item3 <= room.Time);
            foreach (var arc in list)
                if (arcs.Add(arc) && library.arcHit.Valid)
                    oneShots.Add((Spawn(library.arcHit, Ground(arc.to)), Time.time + library.castTime * .5f));
        }

        // ---------- выделение

        private void Selection()
        {
            if (input == null || library.selection == null) return;
            foreach (var unit in input.Selected)
            {
                if (unit == null || !unit.IsAlive) continue;
                if (!selected.TryGetValue(unit, out var live))
                    selected[unit] = live = Spawn(new SkillVfxLibrary.Effect { prefab = library.selection, scale = 1 }, unit.transform.position);
                live.frame = frame;
                live.go.transform.position = unit.transform.position + Vector3.up * .05f;
                float scale = unit.Radius * 2 * library.selectionSize / library.selectionNativeSize;
                live.go.transform.localScale = library.selection.transform.localScale * scale;
            }

            stale.Clear();
            foreach (var pair in selected)
                if (pair.Value.frame != frame) stale.Add(pair.Key);
            foreach (SimulationUnit unit in stale)
            {
                Destroy(selected[unit].go);
                selected.Remove(unit);
            }
        }

        // ---------- общее

        private void Keep((BaseEntity, int) key, SkillVfxLibrary.Effect effect, Vector3 point)
        {
            if (!effect.Valid) return;
            if (!persistent.TryGetValue(key, out var live))
                persistent[key] = live = Spawn(effect, point);
            live.frame = frame;
            Place(live, effect, point);
        }

        private void Sweep()
        {
            stale.Clear();
            foreach (var pair in persistent)
                if (pair.Value.frame != frame) stale.Add(pair.Key);
            foreach ((BaseEntity, int) key in stale)
            {
                Stop(persistent[key]);
                persistent.Remove(key);
            }

            for (int i = oneShots.Count - 1; i >= 0; i--)
                if (Time.time >= oneShots[i].stopAt)
                {
                    Stop(oneShots[i].live);
                    oneShots.RemoveAt(i);
                }

            if (frame % 600 == 0)
            {
                stale.Clear();
                foreach (var pair in casts)
                    if (frame - pair.Value.frame > 60) stale.Add(pair.Key);
                foreach (LearnedSkill skill in stale) casts.Remove(skill);
            }
        }

        private Live Spawn(SkillVfxLibrary.Effect effect, Vector3 point)
        {
            var prefab = effect.prefab;
            var go = Instantiate(prefab, point + Vector3.up * effect.height, prefab.transform.rotation, container);
            go.transform.localScale = prefab.transform.localScale * effect.scale;
            var systems = go.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var system in systems)
            {
                var main = system.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            foreach (var light in go.GetComponentsInChildren<Light>(true))
                light.range *= effect.scale;
            return new Live { go = go, systems = systems, frame = frame };
        }

        private static void Place(Live live, SkillVfxLibrary.Effect effect, Vector3 point)
        {
            if (live.go != null) live.go.transform.position = point + Vector3.up * effect.height;
        }

        private static void Stop(Live live)
        {
            if (live.go == null) return;
            foreach (var system in live.systems)
                if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var light in live.go.GetComponentsInChildren<Light>())
                light.enabled = false;
            Destroy(live.go, FadeTime);
        }

        private Vector3 Ground(Cell cell) => grid.ToPoint(cell);

        private Vector3 Feet(BaseEntity entity) =>
            units.Find(entity) is SimulationUnit unit ? unit.transform.position : grid.ToPoint(entity.Position);

        private float Height(BaseEntity entity) => units.Find(entity) is SimulationUnit unit ? unit.Bounds.size.y : 2f;

        private void OnDestroy()
        {
            if (room != null)
            {
                room.Effects.Impact -= OnImpact;
                room.Effects.WoundTick -= OnWound;
            }
            if (container != null) Destroy(container.gameObject);
        }
    }
}
