using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 주인공 프레임 애니메이션 목록. 메뉴 Ashen/Player/Build Anim Clips From Sprites가 채운다.
    /// 프레임마다 어깨(총 든 팔이 붙는 점) 위치를 적어 두면, 숨쉬기·달리기로 몸이 오르내릴 때 팔이 따라간다.
    /// 어깨 좌표는 그림 파일 기준 픽셀 (왼쪽 위가 0,0, 오른쪽·아래로 증가) = 그림 프로그램에서 읽은 값 그대로.
    /// (0,0)이면 기본 어깨 높이를 쓴다. 인스펙터에서 고치면 다시 빌드하지 않아도 바로 반영된다.
    [CreateAssetMenu(menuName = "Ashen/Player Anim Set", fileName = "PlayerAnimSet")]
    public class PlayerAnimSet : ScriptableObject
    {
        [Serializable]
        public class State
        {
            public string name;
            [Min(1f)] public float fps = 12f;
            public bool loop = true;
            public Sprite[] frames = Array.Empty<Sprite>();
            [Tooltip("프레임별 어깨 위치 (그림 픽셀, 왼쪽 위 기준). 비우거나 (0,0)이면 기본 어깨 높이")]
            public Vector2[] shoulderPx = Array.Empty<Vector2>();
        }

        [Tooltip("어깨 위치를 적지 않은 프레임에서 쓰는 어깨 높이 (발밑에서 유닛, 시판 40px = 0.40)")]
        public float defaultShoulderHeight = 0.40f;
        public List<State> states = new List<State>();

        Dictionary<Sprite, Vector2> lookup;

        public State Find(string stateName) => states.Find(s => s.name == stateName);

        void OnEnable() => lookup = null;
        void OnValidate() => lookup = null;

        /// 이 프레임의 어깨 위치. 몸 스프라이트 피벗(발밑) 기준 로컬 유닛, 오른쪽을 볼 때
        public Vector2 ShoulderLocal(Sprite sprite)
        {
            var fallback = new Vector2(0f, defaultShoulderHeight);
            if (!sprite) return fallback;
            if (lookup == null) Rebuild();
            if (!lookup.TryGetValue(sprite, out var px) || px == Vector2.zero) return fallback;
            // 그림 픽셀(왼쪽 위 기준, y 아래) → 피벗 기준 유닛 (y 위)
            var r = sprite.rect;
            float ppu = sprite.pixelsPerUnit;
            return new Vector2((px.x - sprite.pivot.x) / ppu, (r.height - px.y - sprite.pivot.y) / ppu);
        }

        void Rebuild()
        {
            lookup = new Dictionary<Sprite, Vector2>();
            foreach (var s in states)
            {
                if (s?.frames == null) continue;
                for (int i = 0; i < s.frames.Length; i++)
                {
                    var f = s.frames[i];
                    if (!f || lookup.ContainsKey(f)) continue;
                    lookup[f] = s.shoulderPx != null && i < s.shoulderPx.Length ? s.shoulderPx[i] : Vector2.zero;
                }
            }
        }
    }
}
