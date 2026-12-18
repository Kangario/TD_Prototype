using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed partial class SkillEffects
    {
        public const double VinesRadius = 3, FireRadius = 3, SpiritOrbit = 1.8, SpiritReach = .75;
        private static readonly double[] RaisedPower = { .5, .4, .35, .15 };
        private readonly Room room;
        private readonly List<SkillProjectile> shots = new();
        private readonly List<(Cell position, int generation, Stats original, (Portal gate, int index) origin)> fallen = new();
        private int serial;
        public IReadOnlyList<SkillProjectile> Projectiles => shots;
        public event Action<BaseEntity, bool> Impact;
        public event Action<BaseEntity, SkillId> WoundTick;
        internal void Wound(BaseEntity target, bool poison) =>
            WoundTick?.Invoke(target, poison ? SkillId.Poison : SkillId.Bleeding);
        public event Action<BaseEntity, Characters> Summoned;
        public event Action<Portal, int, Characters> Resurrected;

        internal SkillEffects(Room room) => this.room = room;

        internal void Tick()
        {
            arcs.RemoveAll(a => a.until <= room.Time);
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].Advance(room)) shots.RemoveAt(i);

            var entities = room.Entities;
            int count = entities.Count;
            for (int i = 0; i < count; i++)
            {
                var unit = entities[i];
                if (!unit.IsAlive) continue;
                if (unit is Enemy enemy) enemy.CheckControl();
                unit.Abilities.Status.Tick(unit);
                double expiry = unit.Abilities.Expires;
                if (expiry > 0 && room.Time + 1e-8 >= expiry)
                    unit.Combat.Execute(unit);
            }
            // Новые призывы принимают решения по навыкам со следующего тика.
            for (int i = 0; i < count && !room.IsGameOver; i++)
            {
                var unit = entities[i];
                if (unit.IsAlive) unit.Abilities.Tick(this);
            }
        }

        internal void Shoot(BaseEntity owner, BaseEntity victim, AttackParameters attack, int index) =>
            shots.Add(new SkillProjectile(owner, victim, attack, index));

        internal void Snipe(BaseEntity owner, BaseEntity victim, int damage) =>
            shots.Add(new SkillProjectile(owner, victim, new AttackParameters { Damage = damage }, 0, sniper: true));

        internal void Hit(BaseEntity target, bool holy = false) => Impact?.Invoke(target, holy);

        internal BaseEntity Opponent(BaseEntity owner, BaseEntity except = null)
        {
            BaseEntity nearest = null;
            double radius = owner is MobileEntity ? Math.Max(owner.Stats.AggroRadius, owner.InteractionRadius) : 6;
            double edge = radius * room.World.CellsPerUnit;
            double best = edge * edge;
            foreach (var other in room.Entities)
            {
                if (other == except || !owner.IsOpponent(other)) continue;
                long d = owner.ClosestCell(other.Position).DistanceSquared(other.Position);
                if (d > best) continue;
                best = d;
                nearest = other;
            }
            return nearest;
        }

        internal BaseEntity Ally(BaseEntity owner, bool wounded)
        {
            BaseEntity best = null;
            long distance = long.MaxValue;
            bool Eligible(BaseEntity unit) => wounded ? unit.Stats.Health < unit.Stats.MaxHealth : !unit.Abilities.Blessed;
            foreach (var other in room.Entities)
            {
                if (other == owner || !other.IsAlive || other is not MobileEntity ||
                    other.IsHostile != owner.IsHostile || !Eligible(other)) continue;
                long d = owner.Position.DistanceSquared(other.Position);
                if (d >= distance) continue;
                distance = d;
                best = other;
            }
            return best ?? (Eligible(owner) ? owner : null);
        }

        internal bool Create(BaseEntity source, SummonKind kind, double duration)
        {
            if (!FreeCell(source, out Cell cell)) return false;
            var original = source.Stats;
            var attack = source.Combat.Parameters;
            bool echo = kind == SummonKind.Echo;
            var stats = echo ? new Stats(1, original.MoveSpeed, original.Damage, original.AggroRadius,
                original.InteractionRadius, original.AttackSpeed, original.TownHallDamage, original.AttackSkillCooldown,
                original.HealCooldown, original.LifeSteal)
                : new Stats(Math.Max(1, original.MaxHealth / 2), 0, Math.Max(1, AbilityBook.Round(attack.Damage * .5)),
                    original.AggroRadius * .5, attack.Range * .5, attack.AttacksPerSecond * .5);
            var unit = room.Spawn($"{kind}-{++serial}", cell, stats, echo && source.Combat is not DistanceCombat ? null : new DistanceCombat());
            unit.Abilities.Summon = kind;
            unit.Abilities.Expires = room.Time + duration;
            if (echo)
            {
                unit.Abilities.Mirror(source.Abilities);
                if (source is Characters hero)
                {
                    if (hero.Weapon != WeaponType.None) unit.SetWeapon(hero.Weapon);
                    unit.Progression.Mirror(hero.Progression);
                }
            }
            else
                Array.Clear(unit.Skills, 0, unit.Skills.Length);
            Summoned?.Invoke(source, unit);
            return true;
        }

        private bool FreeCell(BaseEntity source, out Cell cell)
        {
            if (source is Buildings building) return building.TryFindSpawnCell(out cell);
            var cells = room.World.FindGroupPositions(source.Position, 64);
            foreach (Cell candidate in cells)
                if (room.Crowd.IsFree(candidate))
                {
                    cell = candidate;
                    return true;
                }
            cell = default;
            return false;
        }

        // Тело возвращается в пул через две секунды. Для Некро сохраняем только данные смерти.
        internal void RecordDeath(MobileEntity unit)
        {
            var book = unit.Abilities;
            book.TransferMark();
            foreach (var ally in room.Entities)
                if (ally.IsAlive && ally.IsHostile != unit.IsHostile &&
                    ally.Position.DistanceSquared(unit.Position) <= 25L * room.World.CellsPerUnit * room.World.CellsPerUnit)
                    ally.Abilities.Siphon();
            if (book.NoCorpse) return;
            if (unit is Enemy { ReachedTownHall: false })
                fallen.Add((unit.Position, 0, unit.Stats, book.Origin));
            else if (book.Summon == SummonKind.Undead)
                fallen.Add((unit.Position, book.Generation, book.OriginalStats, book.Origin));
        }

        internal bool Raise(BaseEntity caster)
        {
            int index = -1;
            long best = long.MaxValue;
            for (int i = 0; i < fallen.Count; i++)
            {
                long d = caster.Position.DistanceSquared(fallen[i].position);
                if (d >= best) continue;
                best = d;
                index = i;
            }
            if (index == -1) return false;
            var corpse = fallen[index];
            int generation = corpse.generation + 1;
            Stats original = corpse.original;
            double fraction = RaisedPower[Math.Min(generation, RaisedPower.Length) - 1];
            int Scaled(double n) => n == 0 ? 0 : Math.Max(1, AbilityBook.Round(n * fraction));
            var stats = new Stats(Scaled(original.MaxHealth), Scaled(original.MoveSpeed), Scaled(original.Damage),
                original.AggroRadius * fraction, original.InteractionRadius * fraction, original.AttackSpeed * fraction);
            Cell cell = corpse.position;
            if (!room.Crowd.IsFree(cell) && !FreeCell(caster, out cell))
                return false;
            var raised = room.Spawn($"Undead-{++serial}", cell, stats);
            fallen.RemoveAt(index);
            raised.Abilities.Origin = corpse.origin;
            raised.Abilities.OriginalStats = original;
            raised.Abilities.Generation = generation;
            raised.Abilities.Summon = SummonKind.Undead;
            Array.Clear(raised.Skills, 0, raised.Skills.Length);
            Resurrected?.Invoke(corpse.origin.gate, corpse.origin.index, raised);
            return true;
        }

        public static double SpiritAngle(double seconds, int index) => Math.PI * (seconds + index * 2d / 3);

        internal void Pulse(BaseEntity caster, LearnedSkill skill)
        {
            if (skill.Id is not (SkillId.Vines or SkillId.FireField or SkillId.SpiritGuardians)) return;
            if (skill.Id == SkillId.FireField)
            {
                if (room.Time + 1e-8 < skill.NextPulse) return;
                skill.NextPulse += 1;
            }
            double scale = room.World.CellsPerUnit;
            foreach (var victim in room.Entities)
            {
                if (!caster.IsOpponent(victim)) continue;
                double x = (victim.Position.X - caster.Position.X) / scale;
                double y = (victim.Position.Y - caster.Position.Y) / scale;
                switch (skill.Id)
                {
                    case SkillId.Vines:
                        if (skill.Center.DistanceSquared(victim.Position) > VinesRadius * VinesRadius * scale * scale)
                            break;
                        victim.Abilities.SlowUntil = Math.Max(victim.Abilities.SlowUntil, room.Time + room.TickDuration);
                        if (skill.Contacts.Add((victim, victim.SpawnVersion, 0)) && room.Random.NextDouble() < .10)
                            victim.Abilities.RootUntil = skill.ActiveUntil;
                        break;
                    case SkillId.FireField:
                        if (x*x + y*y <= FireRadius * FireRadius)
                            room.DealDamage(caster, victim, 10 + caster.Abilities.SkillDamageBonus + AbilityBook.Round(.01 * victim.Stats.MaxHealth));
                        break;
                    case SkillId.SpiritGuardians:
                        for (int i = 0; i < 3 && victim.IsAlive; i++)
                        {
                            double angle = SpiritAngle(room.Time, i);
                            double dx = x - Math.Cos(angle) * SpiritOrbit, dy = y - Math.Sin(angle) * SpiritOrbit;
                            var key = (victim, victim.SpawnVersion, i);
                            if (dx*dx + dy*dy > SpiritReach * SpiritReach)
                                skill.Contacts.Remove(key);
                            else if (skill.Contacts.Add(key))
                                room.DealDamage(caster, victim, 50 + caster.Abilities.SkillDamageBonus + AbilityBook.Round(.10 * victim.Stats.MaxHealth));
                        }
                        break;
                }
            }
        }
    }

    public sealed class SkillProjectile
    {
        public const double Speed = 14;
        public BaseEntity Source { get; }
        public BaseEntity Target { get; }
        public bool Holy { get; }
        public bool FirstInVolley { get; }
        public double ReleaseAt { get; }
        public double X { get; private set; }
        public double Y { get; private set; }
        public double Travelled { get; private set; }
        private readonly long fromVersion, toVersion;
        private readonly AttackParameters attack;
        private readonly bool sniper;
        private double lastTime;

        public static double Windup(double interval, bool holy) =>
            Math.Min(holy ? .38 : .48, interval * (holy ? .42 : .5));

        internal SkillProjectile(BaseEntity from, BaseEntity to, AttackParameters parameters, int index, bool sniper = false)
        {
            Source = from;
            Target = to;
            Holy = from is Characters { Weapon: WeaponType.Staff };
            fromVersion = from.SpawnVersion;
            toVersion = to.SpawnVersion;
            attack = parameters;
            this.sniper = sniper;
            FirstInVolley = index == 0;
            // Sniper Shot has already spent a second aiming. Stagger multi-attack volleys.
            lastTime = ReleaseAt = from.Room.Time + (sniper ? 0 : Windup(attack.AttackInterval, Holy) + index * .10);
            X = from.Position.X;
            Y = from.Position.Y;
        }

        internal bool Advance(Room room)
        {
            if (Source.SpawnVersion != fromVersion || Target.SpawnVersion != toVersion ||
                !Source.IsAlive || !Target.IsAlive || Source.IsHostile == Target.IsHostile) return true;

            if (lastTime == ReleaseAt)
            {
                X = Source.Position.X;
                Y = Source.Position.Y;
            }
            if (room.Time <= lastTime) return false;

            double dx = Target.Position.X - X, dy = Target.Position.Y - Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double step = Speed * room.World.CellsPerUnit * (room.Time - lastTime);
            lastTime = room.Time;
            if (distance <= step + 1e-8)
            {
                int damage = sniper ? room.DealDamage(Source, Target, attack.Damage)
                                    : Source.Combat.ResolveHit(Target, attack);
                if (damage > 0 && Target.SpawnVersion == toVersion) room.Effects.Hit(Target, Holy);
                return true;
            }
            X += dx * step / distance;
            Y += dy * step / distance;
            Travelled += step;
            return false;
        }
    }
}
