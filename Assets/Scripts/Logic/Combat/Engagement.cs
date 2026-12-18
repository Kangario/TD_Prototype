namespace Game.Logic
{
    // Один автомат на экземпляр пула. Приказ, погоня и возврат не управляют движением одновременно.
    internal sealed class Engagement
    {
        private enum Mode { Patrol, MoveOrder, AttackOrder, SkillOrder, Chase, Return }

        private readonly MobileEntity unit;
        private Mode mode;
        private BaseEntity target;
        private long targetVersion;
        private Cell lastGoal;
        private int slot;
        private bool firstOrderedHit;
        private bool targetHostile;
        private Cell roadAnchor;

        public Cell Anchor { get; private set; }
        public bool IsReturning => mode == Mode.Return;
        public bool OnPatrol => mode == Mode.Patrol;
        public bool CanFightWall => mode is Mode.Patrol or Mode.Chase or Mode.Return;
        public BaseEntity Target => target != null && target.SpawnVersion == targetVersion && target.IsAlive ? target : null;

        public Engagement(MobileEntity unit) => this.unit = unit;

        public void Reset(Cell anchor)
        {
            Anchor = anchor;
            mode = Mode.Patrol;
            target = null;
            firstOrderedHit = false;
        }

        public void MovingTo(Cell goal)
        {
            Reset(goal);
            mode = Mode.MoveOrder;
        }

        public void BeginControl()
        {
            roadAnchor = Anchor;
            if (OnPatrol) unit.PauseRoute();
            else unit.Halt();
            Reset(unit.Position);
        }

        public void EndControl()
        {
            Anchor = roadAnchor;
            Return();
        }

        internal void Disarm()
        {
            if (mode is Mode.Chase or Mode.AttackOrder or Mode.SkillOrder) Return();
        }

        public void Order(BaseEntity victim, int skill = -1)
        {
            if (!unit.IsAlive || !unit.Room.IsActive(victim) || unit is Characters { Unarmed: true } && (skill < 0 || skill == 0))
                return;
            if (unit is Characters && victim is Enemy { Controlled: true } &&
                (skill < 0 || skill < unit.Skills.Length && unit.Skills[skill] is AttackSkill))
                return;
            if (skill >= 0 && (skill >= unit.Skills.Length || unit.Skills[skill] == null ||
                unit.Skills[skill] is PassiveSkill || !unit.Skills[skill].IsReady(unit)))
                return;
            if (skill < 0 && victim == unit)
                return;

            // Мгновенный навык не сбрасывает уже отданный приказ на перемещение.
            if (skill >= 0 && unit.InInteractionRange(victim))
            {
                unit.UseSkill(skill, victim);
                return;
            }
            slot = skill;
            firstOrderedHit = skill < 0;
            Focus(victim, skill < 0 ? Mode.AttackOrder : Mode.SkillOrder);
        }

        private void Focus(BaseEntity victim, Mode next)
        {
            if (unit.IsHostile && OnPatrol)
                unit.PauseRoute();
            else
                unit.Halt();
            target = victim;
            targetVersion = victim.SpawnVersion;
            targetHostile = victim.IsHostile;
            mode = next;
        }

        private double RadiusSquared
        {
            get
            {
                double cells = unit.Stats.AggroRadius * unit.Room.World.CellsPerUnit;
                return cells * cells;
            }
        }

        public bool AllowStep(Cell next)
        {
            if (mode != Mode.Chase || Anchor.DistanceSquared(next) < RadiusSquared)
                return true;
            Return();
            return false;
        }

        public void AfterStep()
        {
            if (OnPatrol && unit.IsHostile)
                Anchor = unit.Position;
            // Быстрый юнит может за один тик пробежать несколько клеток.
            if (Target is BaseEntity victim && InRange(victim))
                unit.Halt();
        }

        private bool InRange(BaseEntity victim) => mode == Mode.SkillOrder && unit.Skills[slot] is HealSkill
            ? unit.InInteractionRange(victim)
            : unit.Combat.CanAttack(victim);

        public void Think()
        {
            if (mode == Mode.MoveOrder)
            {
                if (unit.IsMoving)
                    return;
                Reset(unit.Position);
            }
            if (mode == Mode.Return)
            {
                if (!unit.IsMoving || AtOccupiedAnchor())
                    Return();
                return;
            }

            if (OnPatrol)
            {
                if (unit.Stats.AggroRadius <= 0 || unit.Combat.Parameters.Damage == 0)
                    return;

                BaseEntity nearest = FindNearest();
                if (nearest == null)
                {
                    if (unit is Characters character)
                        character.TryHeal();
                    return;
                }
                Focus(nearest, Mode.Chase);
            }

            BaseEntity victim = Target;
            if (victim == null || victim.IsHostile != targetHostile ||
                (mode == Mode.Chase && (!unit.IsOpponent(victim) || Anchor.DistanceSquared(victim.Position) > RadiusSquared)))
            {
                Return();
                return;
            }

            if (unit is Characters hero && mode != Mode.SkillOrder)
                hero.TryHeal();

            if (!InRange(victim))
            {
                if (!unit.IsMoving || !lastGoal.Equals(victim.Position))
                {
                    lastGoal = victim.Position;
                    if (!unit.Navigate(lastGoal))
                        Return();
                }
                return;
            }

            unit.Halt();
            if (mode == Mode.SkillOrder)
            {
                unit.UseSkill(slot, victim);
                Return();
                return;
            }

            unit.Attack(victim);
            if (unit is Characters attacker && attacker.Abilities.UsesBasicSkills && Target != null && !firstOrderedHit)
                attacker.TryAttackSkill(victim);
            firstOrderedHit = false;
            if (unit.IsAlive && Target == null)
                Return();
        }

        private BaseEntity FindNearest()
        {
            BaseEntity nearest = null;
            double best = RadiusSquared;
            var entities = unit.Room.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                BaseEntity other = entities[i];
                if (!unit.IsOpponent(other))
                    continue;
                long distance = Anchor.DistanceSquared(other.Position);
                if (distance > best || (distance == best && nearest != null))
                    continue;
                best = distance;
                nearest = other;
            }
            return nearest;
        }

        private bool AtOccupiedAnchor()
        {
            double distance = (unit.BodyRadius + 1) * unit.Room.World.CellsPerUnit;
            return unit.Position.DistanceSquared(Anchor) <= distance * distance &&
                !unit.Room.Crowd.IsFree(Anchor, unit);
        }

        private void Return()
        {
            target = null;
            firstOrderedHit = false;
            mode = Mode.Return;
            unit.Halt();
            if (unit.Position.Equals(Anchor) || AtOccupiedAnchor())
            {
                mode = Mode.Patrol;
                if (unit.IsHostile)
                    unit.ResumeRoute();
            }
            else
                unit.Navigate(Anchor);
        }
    }
}
