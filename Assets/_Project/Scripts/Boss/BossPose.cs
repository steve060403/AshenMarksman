using UnityEngine;

namespace Ashen
{
    /// 거상의 한 프레임 자세 (읽기 전용 사본). 보스 내부를 건드리지 않고 그림(스프라이트 리그, 애니메이터 등)을 붙일 때 읽는다.
    /// 좌표는 시판 픽셀 공간(1280x720, y 아래로). 월드 좌표는 Px.ToWorld로 바꾼다 (100px = 1유닛).
    /// 각도는 캔버스 기준(y 아래, 양수 = 화면에서 시계 방향, 라디안). 유니티 Z 회전으로는 -각도.
    public struct BossPose
    {
        /// false면 그리지 않는다 (사망 연출이 끝난 뒤)
        public bool Visible;
        public bool Dead;
        /// 몸 전체 투명도 (사망 시 1 → 0)
        public float Alpha;
        public int Phase;
        public BossState State;

        /// 몸 기준점 = 시판 (640 + sx, oy). 몸통·후광·굴뚝·팔·어깨·발사구가 이 점을 따라 움직인다
        public Vector2 BodyPx;
        /// 머리 기준점 (두건·가면의 원점)
        public Vector2 HeadPx;
        /// 머리 기울기 (droop·turn 합산, 라디안)
        public float HeadAngle;
        /// 머리 가로 배율 (고개를 돌리면 좁아짐)
        public float HeadScaleX;
        /// 고개 돌림 -1..1 (휩쓸기 레이저)
        public float Turn;
        /// 고개 숙임 (그로기 1, 포효 -0.6)
        public float Droop;

        /// 팔 들어 올림 높이(px). 0 = 내림, 200 이상이면 팔이 다 펴지고 230~350에서 뒤 주먹이 사라진다
        public float ArmLiftL, ArmLiftR;
        /// 가슴 발사구 열림 0..1 (2페이즈)
        public float Hatch;
        /// 2페이즈 몸 균열 밝기 (깜빡임 포함)
        public float CrackGlow;
        /// 피격 밝기 0..1 (시판: 회색 값에 45 × HitFlash를 더함)
        public float HitFlash;

        public bool EyeOpen;
        public Vector2 EyePx;
        public float EyeRadius;

        public Vector2 BodyWorld => Px.ToWorld(BodyPx);
        public Vector2 HeadWorld => Px.ToWorld(HeadPx);
        public Vector2 EyeWorld => Px.ToWorld(EyePx);
    }

    /// 앞쪽 거대 주먹 하나 (내려찍기·휩쓸기·손뼉). 플레이어 위에 그려진다
    public struct FistPose
    {
        public Vector2 PosPx;
        /// 1 = 오른손 모양, -1 = 좌우 반전
        public float Side;
        public float Scale;
        /// 박힌 주먹의 붉은 코어 표시 중
        public bool Core;
    }
}
