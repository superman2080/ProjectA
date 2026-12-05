using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShotStudio
{
    /// <summary>
    /// 생성 설정. ⚠ 그림체 · 배경 태그는 여기 필드가 아니라 아트 디렉션 데이터(<see cref="ArtDirectionData"/>,
    /// 프롬프트 블록 <c>illustration2D</c> · <c>illustrationBackground</c>)에서 읽는다 — 아래 필드는 그 파일이 없을 때만 쓰는 예비값이다.
    /// </summary>
    [CreateAssetMenu(menuName = "Shot Studio/Style Profile", fileName = "ShotStyleProfile")]
    public class ShotStyleProfile : ScriptableObject
    {
        [Header("그림체 — 예비값(원천은 ArtDirection.json)")]
        [TextArea(2, 6)] public string stylePositive;
        [TextArea(2, 6)] public string styleNegative;

        public string StylePositive => ArtDirectionData.Prompt("illustration2D")?.positive ?? stylePositive;
        public string StyleNegative => ArtDirectionData.Prompt("illustration2D")?.negative ?? styleNegative;
        public string BackgroundTags => ArtDirectionData.Prompt("illustrationBackground")?.positive ?? backgroundTags;
        public string BackgroundNegative => ArtDirectionData.Prompt("illustrationBackground")?.negative ?? backgroundNegative;
        [TextArea(1, 3)] public string plainBackgroundTags = "simple background, paper background";
        [TextArea(1, 3)] public string backgroundTags = "(detailed background:1.3), (scenery:1.2)";
        [TextArea(1, 3)] public string backgroundNegative = "simple background, plain background, blank background";
        [TextArea(1, 2)] public string baseExpressionTags = "expressionless, closed mouth";

        [Header("생성")]
        public string checkpoint = "waiANIPONYXL_v140";
        public int clipSkip = 2;
        public string sampler = "Euler a";
        public int steps = 28;
        public float cfg = 6.5f;
        public int seed = 19991227;
        [Tooltip("배경 없음 = img2img로 렌더 색을 그대로 쓴다.")]
        public float img2imgDenoise = 0.55f;
        [Tooltip("배경 있음도 img2img다(렌더 색 유지) — 배경이 생기도록 denoise를 높인다.")]
        public float bgImg2imgDenoise = 0.95f; // 배경 칸 인페인트 강도 — 단색 종이 위라 높아야 배경이 생긴다
        public float plainCannyWeight = 0.7f;
        public float plainCannyEnd = 0.9f;
        public float bgCannyWeight = 0.65f;
        public float bgCannyEnd = 0.8f;
        public float bgDepthWeight = 0.5f;
        public float bgDepthEnd = 0.7f;
        public float faceDenoise = 0.55f;
        public string faceModel = "face_yolov8n.pt";
        public string cannyModelPrefix = "xinsir_canny";
        public string depthModelPrefix = "xinsir_depth";
        public string depthModule = "depth_anything";

        [Header("캡처")]
        public Color renderBackground = new Color(0.80f, 0.78f, 0.72f);
        [Tooltip("이 이름을 포함한 오브젝트 아래 렌더러를 '칼'로 본다.")]
        public string[] weaponKeywords = { "Weapon", "Katana", "Sword", "Sheath", "Blade" };
        [Tooltip("서 있기 기본 자세(토르소 바로 뽑기 · 창의 기본값).")]
        public AnimationClip standClip;
        public float standTime;
        public float torsoYaw = 20f;
        public CameraPresetDef[] cameras =
        {
            new CameraPresetDef { camera = ShotCamera.Face, span = 0.22f, width = 1024, height = 1024 },
            new CameraPresetDef { camera = ShotCamera.Bust, span = 0.42f, width = 896, height = 1152 },
            new CameraPresetDef { camera = ShotCamera.Torso, span = 0.6f, width = 832, height = 1216 },
            new CameraPresetDef { camera = ShotCamera.Full, span = 1.1f, width = 832, height = 1216 },
            new CameraPresetDef { camera = ShotCamera.Portrait, span = 0.22f, width = 1024, height = 1024, applyAngle = true, yaw = 25f, pitch = -5f, zoom = 1f },
        };

        [Header("표정 (ArtDirection §6)")]
        public ExpressionPreset[] expressions = Array.Empty<ExpressionPreset>();
        public TagOption[] gazes = Array.Empty<TagOption>();
        public TagOption[] modifiers = Array.Empty<TagOption>();

        [Header("인물")]
        public CharacterEntry[] characters = Array.Empty<CharacterEntry>();

        public CameraPresetDef Camera(ShotCamera c)
        {
            foreach (var d in cameras) if (d.camera == c) return d;
            return new CameraPresetDef { camera = c };
        }

        public CharacterEntry Character(GameObject prefab)
        {
            foreach (var c in characters) if (c.prefab == prefab) return c;
            return null;
        }

        public ExpressionPreset Expression(string name)
        {
            foreach (var e in expressions) if (e.name == name) return e;
            return null;
        }

        public static TagOption Find(TagOption[] list, string name)
        {
            foreach (var t in list) if (t.name == name) return t;
            return null;
        }
    }
}
