// Набор анимаций под оружие или монстра: Override Controller + родная скорость шага и бега.
// Скорости замеряет Tools > P1 Characters > Rebuild Animation Controllers (прогон root motion клипа Walk/Run),
// потому что AnimationClip.averageSpeed у Humanoid-клипов Mixamo занижен до 30%. Значения - при humanScale = 1,
// UnitAnimator умножает их на humanScale конкретного персонажа. Монстры (Generic, клипы на месте): скорость опорной
// ступни при масштабе объекта 1, UnitAnimator умножает её на масштаб объекта.
// blendSpeeds - реальная скорость смеси Walk/Run: клипы разной длины в древе подгоняются под общий цикл,
// и смесь идёт медленнее линейной оценки (у меча в середине 1.8 м/с вместо 2.6) - по таблице ноги не скользят.
using UnityEngine;

/// Меч и посох используют правую кисть, лук — левую.
public enum UnitWeapon { None = 0, Sword = 1, Bow = 2, Staff = 3 }

[CreateAssetMenu(menuName = "P1/Unit Animation Set", fileName = "AnimationSet")]
public class UnitAnimationSet : ScriptableObject
{
    public AnimatorOverrideController controller;
    [Tooltip("Оружие в руках персонажа при выборе этого набора анимаций")]
    public UnitWeapon weapon;
    [Tooltip("Родная скорость клипа Walk, м/с при humanScale = 1 (заполняется при сборке)")]
    public float walkSpeed = 1.4f;
    [Tooltip("Родная скорость клипа Run, м/с при humanScale = 1 (заполняется при сборке)")]
    public float runSpeed = 3.5f;
    [Tooltip("Скорость Locomotion при MoveBlend от 1 (Walk) до 2 (Run) с равным шагом, м/с при масштабе 1 " +
             "(заполняется при сборке, не убывает). Пусто - линейно между walkSpeed и runSpeed")]
    public float[] blendSpeeds;

    /// MoveBlend (1..2), на котором Locomotion идёт со скоростью speed (м/с при масштабе 1)
    public float BlendFor(float speed)
    {
        var v = blendSpeeds;
        if (v == null || v.Length < 2) return 1f + Mathf.InverseLerp(walkSpeed, runSpeed, speed);
        if (speed <= v[0]) return 1f;
        for (int i = 1; i < v.Length; i++)
            if (speed < v[i]) return 1f + (i - 1 + Mathf.InverseLerp(v[i - 1], v[i], speed)) / (v.Length - 1);
        return 2f;
    }
}
