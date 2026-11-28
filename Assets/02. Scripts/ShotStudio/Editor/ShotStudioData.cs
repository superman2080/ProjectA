using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShotStudio
{
    /// <summary>카메라 프리셋. ⚠ 서수가 직렬화 키다 — 새 값은 끝에 붙인다.</summary>
    public enum ShotCamera { Face, Bust, Torso, Full, Portrait } // 서수가 직렬화 키 — 끝에만 붙인다

    [Serializable]
    public class VrmWeight
    {
        [Tooltip("VRM 표정 이름: Neutral · Happy · Angry · Sad · Relaxed · Surprised")]
        public string key = "Neutral";
        [Range(0f, 1f)] public float weight = 1f;
    }

    [Serializable]
    public class ExpressionPreset
    {
        public string name;
        public VrmWeight[] vrm = Array.Empty<VrmWeight>();
        [TextArea(1, 3)] public string tags;
    }

    [Serializable]
    public class TagOption
    {
        public string name;
        public string tags;
    }

    [Serializable]
    public class CameraPresetDef
    {
        public ShotCamera camera;
        [Tooltip("화면 세로에 담을 몸 높이 비율(키 = 1).")]
        public float span = 1.1f;
        public int width = 832;
        public int height = 1216;
        [Tooltip("켜면 이 프리셋을 고를 때 각도 · 높이 · 줌도 아래 값으로 맞춘다(초상화).")]
        public bool applyAngle;
        public float yaw;
        public float pitch;
        public float zoom = 1f;
    }

    [Serializable]
    public class CharacterEntry
    {
        public GameObject prefab;
        [Tooltip("파일 이름 · 폴더 이름. 영문.")]
        public string id;
        [TextArea(2, 5)] public string subjectTags;
        [TextArea(1, 3)] public string negativeTags;
        [Tooltip("얼굴이 가려진 인물(가면 등)은 끈다 — 표정 차분을 만들지 않고 기준 그림만 뽑는다.")]
        public bool hasFace = true;
    }

    /// <summary>자세 북마크 — 같은 값이면 같은 렌더가 나온다(일관성의 단위).</summary>
    [Serializable]
    public class PoseBookmark
    {
        public string name = "새 자세";
        public GameObject prefab;
        public AnimationClip clip;
        public float time;
        [Range(-1f, 1f)] public float headYaw;
        [Range(-1f, 1f)] public float headPitch;
        [Range(-1f, 1f)] public float spineTwist;
        public ShotCamera camera = ShotCamera.Full;
        [Range(-180f, 180f)] public float yaw;
        [Range(-30f, 30f)] public float pitch;
        [Range(0.5f, 2f)] public float zoom = 1f;
        public bool showWeapon = true;
        public bool background;
        public string backgroundPrompt = "night, city street, snow, 1990s japan, street lamps";
        [Tooltip("배경을 지운 투명 PNG로 저장한다(배경 넣기보다 우선).")]
        public bool transparent;
        public string extraTags = "";
        public string extraNegative = "";
        public int seed = -1;
        [Tooltip("북마크에 함께 남기는 표정 · 시선 · 덧붙임(불러오면 체크가 복원된다).")]
        public string[] expressions = System.Array.Empty<string>();
        public string gaze = "";
        public string[] modifiers = System.Array.Empty<string>();

        public PoseBookmark Clone()
        {
            var c = (PoseBookmark)MemberwiseClone();
            c.expressions = (string[])expressions?.Clone() ?? System.Array.Empty<string>();
            c.modifiers = (string[])modifiers?.Clone() ?? System.Array.Empty<string>();
            return c;
        }
    }

    /// <summary>결과 한 장의 기록(같은 이름 .json). 이것만으로 다시 뽑을 수 있어야 한다 — Claude 재생성의 입력.</summary>
    [Serializable]
    public class ShotRecord
    {
        public int version = 1;
        public string character;
        public string stage;            // "base" | "face"
        public string createdAt;
        public string bookmark;
        public string expression;
        public string gaze;
        public string[] modifiers = Array.Empty<string>();
        public string memo = "";

        public string renderPath;
        public string basePath;
        public string outputPath;

        public string checkpoint;
        public int clipSkip;
        public string sampler;
        public int steps;
        public float cfg;
        public int width;
        public int height;
        public int seed;

        public string prompt;
        public string negative;
        public bool background;
        public string bgPrompt;
        public string bgNegative;
        public float bgDenoise;
        public bool transparent;
        public float denoise;
        public float cannyWeight;
        public float cannyEnd;
        public float depthWeight;
        public float depthEnd;
        public string cannyModel;
        public string depthModel;
        public string depthModule;

        public string facePrompt;
        public string faceNegative;
        public float faceDenoise;
        public string faceModel;

        public string addTags = "";
        public string addNegative = "";

        public string prefabPath;
        public string clipPath;
        public float time;
        public float headYaw;
        public float headPitch;
        public float spineTwist;
        public ShotCamera camera;
        public float yaw;
        public float pitch;
        public float zoom;
        public bool showWeapon;
    }

    /// <summary>Claude 재생성의 덮어쓸 값(JSON). 비운 값은 기록 그대로.</summary>
    [Serializable]
    public class ShotOverrides
    {
        public string addTags = "";
        public string addNegative = "";
        public int seed = -1;
        public float denoise = -1f;
        public float faceDenoise = -1f;
        public float cannyWeight = -1f;
        public float depthWeight = -1f;
        public string memo = "";
    }
}
