using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class SimulationUnit : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float height = 1.8f;
        [SerializeField, Min(0.1f)] private float radius = 0.48f;
        [SerializeField, Range(0, 0.5f)] private float cornerRadius = 0.45f;
        [SerializeField, Min(1)] private float turnSpeed = 480f;

        private UnitAnimator animator;
        private UnitWeapons weapons;
        private Vector3 attackDirection;
        private BaseEntity aimTarget;
        private long aimVersion;
        private float faceUntil;
        private bool aiming;

        private BaseEntity entity;
        private long version;
        private SimulationGrid? spawnGrid;
        internal BuildingGame Source { get; set; }
        internal int ModelIndex { get; set; }
        internal Material Projection { get; set; }
        private Renderer[] surfaces;
        private Material[][] originals;

        private void UpdateProjection()
        {
            if (!Projection) return;
            bool active = Entity.Abilities.Invisible || Entity.Abilities.Active(SkillId.Shadow) ||
                Entity.Abilities.Summon is SummonKind.Echo or SummonKind.Undead;
            if (active == (surfaces != null)) return;
            if (active)
            {
                surfaces = GetComponentsInChildren<Renderer>(true);
                originals = new Material[surfaces.Length][];
                for (int i = 0; i < surfaces.Length; i++)
                {
                    originals[i] = surfaces[i].sharedMaterials;
                    var tint = new Material[originals[i].Length];
                    System.Array.Fill(tint, Projection);
                    surfaces[i].sharedMaterials = tint;
                }
            }
            else
            {
                for (int i = 0; i < surfaces.Length; i++)
                    if (surfaces[i]) surfaces[i].sharedMaterials = originals[i];
                surfaces = null;
                originals = null;
            }
        }

        public BaseEntity Entity => entity != null && entity.SpawnVersion == version ? entity : null;
        public bool IsAlive => isActiveAndEnabled && Entity != null && Entity.IsAlive;
        public float Radius => radius;
        public Bounds Bounds => new Bounds(transform.position + Vector3.up * (height / 2),
                                           new Vector3(radius * 2, height, radius * 2));

        private void Awake()
        {
            animator = GetComponentInChildren<UnitAnimator>();
            weapons = GetComponentInChildren<UnitWeapons>();
        }

        public void BindSpawned(MobileEntity value, SimulationGrid grid)
        {
            // Модели героев увеличены корнем префаба: рост и радиус юнита идут следом.
            if (value is Characters)
            {
                height *= transform.localScale.y;
                radius *= transform.localScale.x;
            }

            if (value is Enemy)
            {
                // Only the Enemies / Enemies pair is disabled in the physics matrix.
                int layer = LayerMask.NameToLayer("Enemies");
                var bodies = GetComponentsInChildren<Collider>(true);
                foreach (var body in bodies)
                    body.gameObject.layer = layer;
                if (bodies.Length == 0)
                {
                    gameObject.layer = layer;
                    var capsule = gameObject.AddComponent<CapsuleCollider>();
                    capsule.center = Vector3.up * (height / 2);
                    capsule.height = height;
                    capsule.radius = radius;
                }
            }

            if (value is Enemy { IsBoss: true })
            {
                const float scale = 1.75f;
                transform.localScale *= scale;
                height *= scale;
                radius *= scale;
            }
            Bind(value);
            spawnGrid = grid;
        }

        private void LateUpdate()
        {
            if (!spawnGrid.HasValue)
                return;

            if (Entity == null)
                Destroy(gameObject);
            else
                Sync(spawnGrid.Value);
        }

        public void Bind(BaseEntity value)
        {
            Unbind();
            if (value?.Combat == null)
                return;

            entity = value;
            version = value.SpawnVersion;
            attackDirection = Vector3.zero;
            aiming = false;
            aimTarget = null;
            faceUntil = 0;
            if (value is Characters hero && Source is TownHallGame)
            {
                hero.WeaponChanged += ShowWeapon;
                ShowWeapon(hero.Weapon);
            }
            value.Combat.Attacked += OnAttack;
            value.Combat.Damaged += OnDamage;
            value.Combat.Died += OnDeath;
            if (animator != null)
                animator.SetDead(!value.IsAlive);
        }

        private void OnDestroy() => Unbind();

        public void Unbind()
        {
            spawnGrid = null;
            if (Entity != null)
            {
                if (entity is Characters hero) hero.WeaponChanged -= ShowWeapon;
                entity.Combat.Attacked -= OnAttack;
                entity.Combat.Damaged -= OnDamage;
                entity.Combat.Died -= OnDeath;
            }
            entity = null;
        }

        private void ShowWeapon(WeaponType weapon)
        {
            if (!animator || Source is not TownHallGame hall) return;
            var set = hall.Animations(weapon);
            if (set && animator.animationSet != set) animator.SetAnimationSet(set);
        }

        private void OnAttack(BaseEntity target, int damageDealt)
        {
            float interval = (float)Entity.Combat.AttackInterval;
            bool holy = Entity is Characters { Weapon: WeaponType.Staff };
            float release = Entity.Combat is DistanceCombat ? (float)SkillProjectile.Windup(interval, holy) : 0;
            aimTarget = target;
            aimVersion = target.SpawnVersion;
            faceUntil = Time.time + release;
            attackDirection = DirectionTo(target);
            if (animator) animator.PlayAttack(interval, release);
        }

        private Vector3 DirectionTo(BaseEntity target) =>
            new Vector3(target.Position.X - Entity.Position.X, 0, target.Position.Y - Entity.Position.Y);

        internal bool DrawArrow(out Vector3 nock, out Vector3 grip)
        {
            nock = grip = default;
            if (!weapons || weapons.Current != UnitWeapon.Bow || !weapons.bowSlot || !weapons.swordSlot)
                return false;
            nock = weapons.swordSlot.position;
            grip = Muzzle(false);
            return true;
        }

        internal Vector3 Muzzle(bool holy)
        {
            if (weapons)
            {
                if (holy && weapons.Current == UnitWeapon.Staff && weapons.swordSlot)
                    return weapons.swordSlot.position + weapons.swordSlot.up * (.78f * transform.lossyScale.y);
                if (!holy && weapons.Current == UnitWeapon.Bow && weapons.bowSlot)
                    return weapons.bowSlot.position + Vector3.up * (.04f * transform.lossyScale.y);
            }
            return transform.position + Vector3.up * (height * .65f);
        }

        internal void PlaySupport()
        {
            if (animator && !aiming && Entity is Characters { Weapon: WeaponType.Staff })
                animator.PlayCast(UnitAnimator.CastKind.Support);
        }

        private void OnDamage(BaseEntity attacker, int damageTaken)
        {
            if (damageTaken > 0 && IsAlive && animator != null)
                animator.PlayHit();
        }

        private void OnDeath()
        {
            if (Entity is Enemy enemy && enemy.ReachedTownHall)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            if (Entity is Buildings)
                gameObject.SetActive(false);
            if (animator != null)
                animator.SetDead(true);
        }

        public void Sync(SimulationGrid grid)
        {
            if (!IsAlive || Entity is not MobileEntity mobile)
                return;

            UpdateProjection();
            bool wasAiming = aiming;
            aiming = mobile.Abilities.Status.AimTarget != null;
            if (aiming && !wasAiming && animator && mobile.Combat is DistanceCombat)
                animator.PlayAttack(1, 1);
            bool moving = Move(grid, mobile);

            if (animator != null)
            {
                float speed = moving ? (float)mobile.MoveSpeed : 0;
                animator.SetMoveSpeed(speed);
            }
        }

        private bool Move(SimulationGrid grid, MobileEntity mobile)
        {
            var sample = grid.Core.SampleMovement(mobile);
            Vector3 from = grid.ToPoint(sample.from);
            Vector3 to = grid.ToPoint(sample.to);
            float progress = sample.progress;
            Vector3 point = Vector3.Lerp(from, to, progress);
            Vector3 direction = to - from;
            float blend = cornerRadius * grid.CellSize;
            float distance = direction.magnitude;

            if (distance > 0 && blend > 0)
            {
                if (progress * distance < blend)
                {
                    Vector3 previous = grid.ToPoint(sample.previous);
                    RoundCorner(previous, from, to, progress * distance, blend, ref point, ref direction);
                }
                else if ((1 - progress) * distance < blend)
                {
                    Vector3 following = grid.ToPoint(sample.following);
                    RoundCorner(from, to, following, (progress - 1) * distance, blend, ref point, ref direction);
                }
            }

            point.y = transform.position.y;
            transform.position = point;
            bool moving = direction != Vector3.zero;
            if (mobile.Abilities.Status.AimTarget is BaseEntity sniperTarget)
                direction = attackDirection = DirectionTo(sniperTarget);
            else if (Time.time < faceUntil && aimTarget != null && aimTarget.SpawnVersion == aimVersion && aimTarget.IsAlive)
                direction = attackDirection = DirectionTo(aimTarget);
            else if (moving)
                attackDirection = Vector3.zero;
            else
                direction = attackDirection;

            if (direction == Vector3.zero)
                return false;

            Quaternion facing = Quaternion.LookRotation(direction);
            float angle = Quaternion.Angle(transform.rotation, facing);
            float maxTurn = Time.time < faceUntil ? Mathf.Max(turnSpeed, angle / Mathf.Max(.04f, faceUntil - Time.time)) : turnSpeed;
            float eased = angle * (1 - Mathf.Exp(-20 * Time.deltaTime));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, Mathf.Min(eased, maxTurn * Time.deltaTime));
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
