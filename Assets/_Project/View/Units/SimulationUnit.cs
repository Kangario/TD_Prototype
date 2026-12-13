using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class SimulationUnit : MonoBehaviour
    {
        private enum CombatType { Close, Distance }

        [SerializeField, Min(1)] private int health = 100;
        [SerializeField, Min(0)] private int moveSpeed = 3;
        [SerializeField, Min(0)] private int damage = 10;
        [SerializeField] private CombatType combatType;
        [SerializeField, Min(1)] private int attackRange = 6;
        [SerializeField, Min(0.1f)] private float height = 1.8f;
        [SerializeField, Min(0.1f)] private float radius = 0.48f;
        [SerializeField, Range(0, 0.5f)] private float cornerRadius = 0.45f;
        [SerializeField, Min(1)] private float turnSpeed = 480f;

        private UnitAnimator animator;
        private Vector3 attackDirection;

        public BaseEntity Entity { get; private set; }
        public bool IsAlive => isActiveAndEnabled && Entity != null && Entity.IsAlive;
        public float Radius => radius;
        public Bounds Bounds => new Bounds(transform.position + Vector3.up * (height / 2),
                                           new Vector3(radius * 2, height, radius * 2));

        private void Start()
        {
            animator = GetComponentInChildren<UnitAnimator>();
        }

        internal void Spawn(Room room, Cell cell)
        {
            CombatBase combat = combatType == CombatType.Close
                ? new CloseCombat()
                : new DistanceCombat(attackRange);

            Entity = room.Spawn(name, cell, new Stats(health, moveSpeed, damage), combat);
            combat.Attacked += OnAttack;
            combat.Damaged += OnDamage;
            combat.Died += OnDeath;
        }

        private void OnDestroy()
        {
            if (Entity == null)
                return;

            Entity.Combat.Attacked -= OnAttack;
            Entity.Combat.Damaged -= OnDamage;
            Entity.Combat.Died -= OnDeath;
        }

        private void OnAttack(BaseEntity target, int damageDealt)
        {
            attackDirection = new Vector3(target.Position.X - Entity.Position.X, 0,
                                          target.Position.Y - Entity.Position.Y);
            if (animator != null)
                animator.PlayAttack(0);
        }

        private void OnDamage(BaseEntity attacker, int damageTaken)
        {
            if (IsAlive && animator != null)
                animator.PlayHit();
        }

        private void OnDeath()
        {
            if (animator != null)
                animator.SetDead(true);
        }

        internal void Sync(SimulationRunner runner)
        {
            if (!Entity.IsAlive)
                return;

            bool moving = Move(runner);

            if (animator != null)
            {
                float speed = moving ? Entity.Stats.MoveSpeed * runner.CellSize : 0;
                animator.SetMoveSpeed(speed);
            }
        }

        private bool Move(SimulationRunner runner)
        {
            var sample = runner.Core.SampleMovement(Entity);
            Vector3 from = runner.ToPoint(sample.from);
            Vector3 to = runner.ToPoint(sample.to);
            float progress = sample.progress;
            Vector3 point = Vector3.Lerp(from, to, progress);
            Vector3 direction = to - from;
            float blend = cornerRadius * runner.CellSize;
            float distance = direction.magnitude;

            if (distance > 0 && blend > 0)
            {
                if (progress * distance < blend)
                {
                    Vector3 previous = runner.ToPoint(sample.previous);
                    RoundCorner(previous, from, to, progress * distance, blend, ref point, ref direction);
                }
                else if ((1 - progress) * distance < blend)
                {
                    Vector3 following = runner.ToPoint(sample.following);
                    RoundCorner(from, to, following, (progress - 1) * distance, blend, ref point, ref direction);
                }
            }

            point.y = transform.position.y;
            transform.position = point;
            bool moving = direction != Vector3.zero;
            if (moving)
                attackDirection = Vector3.zero;
            else
                direction = attackDirection;

            if (direction == Vector3.zero)
                return false;

            Quaternion facing = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
            return moving;
        }

        private static void RoundCorner(Vector3 before, Vector3 corner, Vector3 after,
            float distance, float radius, ref Vector3 point, ref Vector3 direction)
        {
            Vector3 incoming = (corner - before).normalized;
            Vector3 outgoing = (after - corner).normalized;
            if (incoming == Vector3.zero || outgoing == Vector3.zero || incoming == -outgoing)
                return;

            float t = 0.5f + distance / (2 * radius);
            Vector3 a = Vector3.Lerp(corner - incoming * radius, corner, t);
            Vector3 b = Vector3.Lerp(corner, corner + outgoing * radius, t);
            point = Vector3.Lerp(a, b, t);
            direction = b - a;
        }
    }
}
