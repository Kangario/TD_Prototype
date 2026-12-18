using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed partial class SkillEffects
    {
        private readonly List<(Cell from, Cell to, double until)> arcs = new();
        public IReadOnlyList<(Cell from, Cell to, double until)> Arcs => arcs;
        public event Action<MobileEntity> SlimeSpawned;
        public event Action<Barricade> WallBuilt;

        internal void Arc(Cell from, Cell to) => arcs.Add((from,to,room.Time + .35));

        internal void Lightning(BaseEntity caster, BaseEntity first, bool fading = false)
        {
            var hit = new HashSet<BaseEntity>();
            Cell from = caster.Position;
            var next = first;
            while (next != null && hit.Count < (fading ? 5 : 6))
            {
                hit.Add(next);
                arcs.Add((from, next.Position, room.Time + .35));
                from = next.Position;
                room.DealDamage(caster, next, fading
                    ? AbilityBook.Round((80 + caster.Abilities.SkillDamageBonus) * Math.Pow(.8,hit.Count-1))
                    : 50 + caster.Abilities.SkillDamageBonus +
                    AbilityBook.Round(.05 * next.Stats.MaxHealth));
                next = null;
                long best = long.MaxValue;
                foreach (var candidate in room.Entities)
                {
                    if (!caster.IsOpponent(candidate) || hit.Contains(candidate)) continue;
                    long distance = from.DistanceSquared(candidate.Position);
                    if (fading && distance > 16L * room.World.CellsPerUnit * room.World.CellsPerUnit) continue;
                    if (distance >= best) continue;
                    best = distance;
                    next = candidate;
                }
            }
        }

        internal bool Slime(BaseEntity caster)
        {
            if (!FreeCell(caster, out Cell cell)) return false;
            var stats = new Stats(10, 3, 10, 5, 1.25, townHallDamage: 10);
            string name = $"Slime-{++serial}";
            MobileEntity slime;
            if (caster is Enemy enemy && enemy.IsHostile)
            {
                var minion = room.SpawnEnemy(name, cell, stats, wave: enemy.SpawnWave);
                enemy.ShareRoute(minion);
                slime = minion;
            }
            else slime = room.Spawn(name, cell, stats);
            slime.Abilities.Summon = SummonKind.Slime;
            Array.Clear(slime.Skills, 0, slime.Skills.Length);
            SlimeSpawned?.Invoke(slime);
            return true;
        }

        internal bool Conjure(BaseEntity caster)
        {
            if (!FreeCell(caster,out var cell)) return false;
            var (kind, stats) = (caster is Characters hero ? hero.Weapon : WeaponType.None) switch
            {
                WeaponType.Sword => (SummonKind.Earth,new Stats(220,2,28,6,1.6,.8)),
                WeaponType.Bow => (SummonKind.Air,new Stats(80,5,16,7,5,2)),
                WeaponType.Staff => (SummonKind.Water,new Stats(130,3,22,6,4,1.2)),
                _ => (SummonKind.Fire,new Stats(100,3,40,6,3))
            };
            MobileEntity pet;
            string id = $"{kind}-{++serial}";
            if (caster is Enemy enemy && caster.IsHostile)
            {
                var minion = room.SpawnEnemy(id,cell,stats,new DistanceCombat(),enemy.SpawnWave);
                enemy.ShareRoute(minion);
                pet = minion;
            }
            else pet = room.Spawn(id,cell,stats,kind == SummonKind.Earth ? null : new DistanceCombat());
            pet.Abilities.Summon = kind;
            pet.Abilities.Expires = room.Time + SkillId.Elemental.Duration();
            Array.Clear(pet.Skills,0,pet.Skills.Length);
            SlimeSpawned?.Invoke(pet);
            return true;
        }

        internal bool BuildWall(BaseEntity caster, BaseEntity victim, bool force = false)
        {
            int scale = room.World.CellsPerUnit;
            var start = caster.ClosestCell(victim.Position);
            int dx = victim.Position.X - start.X, dy = victim.Position.Y - start.Y;
            bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
            int x = horizontal ? Math.Sign(dx) : 0;
            int y = horizontal ? 0 : Math.Sign(dy);
            int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
            bool Place(Cell cell)
            {
                if (!room.CanPlaceBuilding(cell, 1) || !room.Crowd.IsFree(cell)) return false;
                var wall = room.SpawnBarricade($"Barricade-{++serial}", cell, caster.IsHostile, horizontal);
                if (force)
                {
                    wall.Force = true;
                    wall.AddHealthCapacity(150);
                    wall.Abilities.Expires = room.Time + SkillId.ForceWall.Duration();
                }
                WallBuilt?.Invoke(wall);
                return true;
            }
            for (int d = Math.Min(2 * scale, distance / 2); d >= scale; d--)
            {
                var cell = new Cell(start.X + x * d, start.Y + y * d);
                if (Place(cell)) return true;
            }
            // In melee the two bodies may already touch. Cover the nearest open flank.
            return Place(new Cell(start.X + (x-y)*scale, start.Y + (y+x)*scale)) ||
                Place(new Cell(start.X + (x+y)*scale, start.Y + (y-x)*scale));
        }
    }
}
