using Game.Logic;
using UnityEngine;

namespace Game.View
{
    [CreateAssetMenu(menuName = "Game/Unit", fileName = "Unit")]
    public sealed class UnitDefinition : ScriptableObject
    {
        public string title;
        [Tooltip("Эмблема в списке найма или очереди портала. PNG с прозрачностью, 128 × 128.")]
        public Texture2D icon;
        public GameObject prefab;
        [Min(1)] public int health = 100;
        [Tooltip("Скорость передвижения, м/с")]
        [Min(0)] public float speed = 3;
        [Min(0)] public int damage = 10;
        [Header("Бой")]
        [Min(0)] public float aggroRadius = 5;
        [Min(0.1f)] public float attackRadius = 1.25f;
        [Tooltip("Обычные атаки в секунду")]
        [Min(0.01f)] public float attackSpeed = 1;
        [Header("Навыки персонажа")]
        [Min(0.1f)] public float attackSkillCooldown = 4;
        [Min(0.1f)] public float healCooldown = 8;
        [Tooltip("Доля нанесённого урона, которая восстанавливает здоровье")]
        [Range(0, 1)] public float lifeSteal = 0.2f;
        [Header("Враг")]
        [Min(0)] public int townHallDamage = 25;
        [Tooltip("Расход энергии волны при выпуске врага.")]
        [Min(1)] public int energyCost = 1;
        [Min(1)] public int firstWave = 1;
        [Tooltip("Reserve up to half of the shared wave budget for this enemy type.")]
        public bool halfBudget;
        public bool isBeast;

        public Stats Stats => new Stats(health, speed, damage, aggroRadius, attackRadius, attackSpeed,
            townHallDamage, attackSkillCooldown, healCooldown, lifeSteal);
    }
}
