using UnityEngine;

namespace Ashen
{
    /// 무기 외형: 총 든 팔 그림, 탄창 그림, 총구 위치. 수치(GunStatsSO)와 짝을 이룬다.
    /// 장비를 바꿀 때 PlayerAnimDriver.SetWeapon으로 교체한다 (스프라이트 그림이 켜져 있을 때만 보임).
    /// 그림 규칙: 피벗 = 어깨(팔이 붙는 점), 총구가 오른쪽을 보게.
    [CreateAssetMenu(menuName = "Ashen/Weapon Visual", fileName = "WeaponVisual")]
    public class WeaponVisualSO : ScriptableObject
    {
        [Tooltip("총 든 팔 + 총 (피벗 = 어깨)")]
        public Sprite arm;
        [Tooltip("탄창 (팔과 같은 피벗). 없으면 탄창을 따로 그리지 않음")]
        public Sprite mag;
        [Tooltip("어깨 기준 총구 위치 (유닛, 총구 방향 = +x). 총알·총구 불꽃이 여기서 나간다")]
        public Vector2 muzzle = new Vector2(0.54f, 0f);
        [Tooltip("장전 시작 후 탄창이 빠져 있는 구간 (초)")]
        public Vector2 magOutWindow = new Vector2(0.15f, 0.7f);
    }
}
