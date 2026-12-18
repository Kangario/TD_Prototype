// Слоты оружия героя: Slot_Sword на правой кисти, Slot_Bow на левой (ставит Tools > P1 Characters > Setup Weapon Slots).
// Оси слота: начало - точка хвата в кулаке, up - вдоль оружия (клинок / верхнее плечо лука), forward - лезвие / спинка лука
// (от стрелка к цели). Модель оружия лежит в слоте ребёнком; двигать посадку - трансформом слота.
// Что показывать, решает набор анимаций (UnitAnimationSet.weapon): UnitAnimator.SetAnimationSet зовёт Show.
// Посох использует тот же хват, что и меч. Модель создаётся при первом выборе Staff.
using UnityEngine;

public class UnitWeapons : MonoBehaviour
{
    public Transform swordSlot, bowSlot;
    public GameObject sword, bow;
    public GameObject staffPrefab;
    [SerializeField] private GameObject staff;

    public UnitWeapon Current { get; private set; }

    public void Show(UnitWeapon weapon)
    {
        Current = weapon;
        if (sword != null) sword.SetActive(weapon == UnitWeapon.Sword);
        if (bow != null) bow.SetActive(weapon == UnitWeapon.Bow);
        if (weapon == UnitWeapon.Staff && staff == null && staffPrefab != null && swordSlot != null)
        {
            staff = Instantiate(staffPrefab, swordSlot, false);
            staff.transform.localPosition = new Vector3(0.007f, 0.08f, 0.007f);
            staff.transform.localRotation = Quaternion.identity;
            staff.transform.localScale = Vector3.one * 0.8f;
        }
        if (staff != null) staff.SetActive(weapon == UnitWeapon.Staff);
    }
}
