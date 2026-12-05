using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ShotStudio
{
    /// <summary>기본 데이터 에셋 — 없으면 ArtDirection 값으로 만든다(창을 처음 열 때).</summary>
    public static class ShotStudioAssets
    {
        public const string DataDir = "Assets/04. Datas/ShotStudio";
        public const string ProfilePath = DataDir + "/ShotStyleProfile.asset";
        public const string LibraryPath = DataDir + "/PoseLibrary.asset";

        public static ShotStyleProfile LoadOrCreateProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<ShotStyleProfile>(ProfilePath);
            if (p != null) return p;
            Directory.CreateDirectory(DataDir);
            p = ScriptableObject.CreateInstance<ShotStyleProfile>();
            FillDefaults(p);
            AssetDatabase.CreateAsset(p, ProfilePath);
            AssetDatabase.SaveAssets();
            return p;
        }

        public static PoseLibrary LoadOrCreateLibrary()
        {
            var l = AssetDatabase.LoadAssetAtPath<PoseLibrary>(LibraryPath);
            if (l != null) return l;
            Directory.CreateDirectory(DataDir);
            l = ScriptableObject.CreateInstance<PoseLibrary>();
            l.folders.AddRange(new[]
            {
                "Assets/99. External Assets/Dialogue_Anims/Animations",
                "Assets/05. Animations/Clip/Idle",
                "Assets/99. External Assets/Samurai_Katana/Animations/Basic",
                "Assets/05. Animations/Clip/Move",
            });
            AssetDatabase.CreateAsset(l, LibraryPath);
            AssetDatabase.SaveAssets();
            return l;
        }

        /// <summary>폴더 안 휴머노이드 클립(FBX 안 클립 포함, 프리뷰 클립 제외).</summary>
        public static AnimationClip[] ClipsIn(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new AnimationClip[0];
            return AssetDatabase.FindAssets("t:AnimationClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__") && c.humanMotion)
                .OrderBy(c => c.name).ToArray();
        }

        public static AnimationClip FirstClip(string assetPath) =>
            AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        private static void FillDefaults(ShotStyleProfile p)
        {
            // 예비값 — 실제로는 ArtDirection.json의 illustration2D 블록을 읽는다(ShotStyleProfile.StylePositive)
            p.stylePositive = "score_9, score_8_up, score_7_up, source_anime, rating_safe, 1990s \\(style\\), retro artstyle, anime screencap, cel shading, flat color, limited palette, muted colors, film grain, hand-drawn";
            p.styleNegative = "score_4, score_5, score_6, source_furry, source_pony, rating_explicit, nsfw, worst quality, low quality, signature, watermark, text, vibrant colors, saturated, glossy, shiny skin, bloom, 3d, realistic, detailed shading, gradient, glowing weapon, neon lights, purple lighting, pink lighting, rim light";
            p.standClip = FirstClip("Assets/99. External Assets/Samurai_Katana/Animations/Basic/StandIdle.FBX");

            // ArtDirection §6-1
            p.expressions = new[]
            {
                E("무표정", "expressionless, closed mouth, cold eyes", ("Neutral", 1f)),
                E("경계", "serious, narrowed eyes, closed mouth", ("Angry", 0.2f)),
                E("피곤", "tired, half-closed eyes, parted lips", ("Relaxed", 0.4f)),
                E("희미한미소", "light smile, closed mouth smile", ("Happy", 0.3f)),
                E("비웃음", "smirk, half-closed eyes, disdain", ("Happy", 0.2f), ("Angry", 0.2f)),
                E("찡그림", "frown, furrowed brow, wavy mouth", ("Angry", 0.3f)),
                E("곤란함", "troubled eyebrows, closed mouth, sweatdrop", ("Sad", 0.3f)),
                E("망설임", "biting lip, looking down, hesitant", ("Sad", 0.2f)),
                E("의아함", "raised eyebrow, slightly open mouth, confused", ("Surprised", 0.3f)),
                E("웃음", "smile, open mouth, closed eyes", ("Happy", 0.8f)),
                E("분노", "angry, v-shaped eyebrows, glaring, clenched teeth", ("Angry", 0.8f)),
                E("경멸", "disgust, scowl, looking down on viewer", ("Angry", 0.5f)),
                E("슬픔", "sad, downcast eyes, trembling lips", ("Sad", 0.7f)),
                E("놀람", "surprised, wide-eyed, open mouth, constricted pupils", ("Surprised", 0.8f)),
                E("고통", "wince, one eye closed, clenched teeth, pain", ("Angry", 0.4f), ("Sad", 0.4f)),
                E("절망", "empty eyes, shaded face, parted lips", ("Sad", 0.5f)),
            };
            // §6-2 · §6-3
            p.gazes = new[]
            {
                T("정면", "looking at viewer"), T("옆", "looking away"), T("아래", "looking down"),
                T("뒤돌아봄", "looking back"), T("눈감음", "closed eyes"),
            };
            p.modifiers = new[]
            {
                T("눈물", "tears, tearing up"), T("소리없는울음", "streaming tears, expressionless"), T("땀", "sweat"),
                T("상처", "bruise, blood on face"), T("얼굴그늘", "shaded face"), T("홍조", "blush"),
            };

            p.characters = new[]
            {
                new CharacterEntry
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/03. Prefabs/Player_KiraGirl.prefab"),
                    id = "Kira",
                    subjectTags = "1girl, solo, petite, (black hair:1.3), hair bun, (red hair ribbon:1.2), long sidelocks, (crimson red eyes:1.3), pale skin, bandaid on cheek, (crimson red knit scarf:1.4), (black coat:1.2), black hooded coat, dark turtleneck, black gloves, (black pantyhose:1.3), black boots",
                    negativeTags = "multiple girls, white pantyhose, white scarf, striped scarf, red coat, grey coat, red hair, brown scarf, brown eyes, orange eyes",
                    hasFace = true,
                },
                new CharacterEntry
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/03. Prefabs/TutorialEnemy/Enemy_HannyaYakuza.prefab"),
                    id = "HannyaYakuza",
                    subjectTags = "1boy, solo, male focus, yakuza, (red hannya mask:1.3), oni mask, horns, covered face, (golden eyes:1.3), (mask eyes:1.2), no human eyes, slicked back hair, black hair, (black suit:1.2), black jacket, white shirt, black necktie, black pants",
                    negativeTags = "1girl, multiple boys, visible face, blue mask, white mask, human eyes, eyelids, eyelashes, skin around eyes, wrinkles",
                    hasFace = false,
                },
            };
        }

        private static ExpressionPreset E(string name, string tags, params (string key, float w)[] vrm) =>
            new ExpressionPreset { name = name, tags = tags, vrm = vrm.Select(v => new VrmWeight { key = v.key, weight = v.w }).ToArray() };

        private static TagOption T(string name, string tags) => new TagOption { name = name, tags = tags };
    }
}
