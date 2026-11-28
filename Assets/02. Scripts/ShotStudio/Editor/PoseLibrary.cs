using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShotStudio
{
    [CreateAssetMenu(menuName = "Shot Studio/Pose Library", fileName = "PoseLibrary")]
    public class PoseLibrary : ScriptableObject
    {
        [Tooltip("휴머노이드 클립을 찾을 폴더(Assets/…). 새 자세 클립은 여기 넣으면 목록에 오른다.")]
        public List<string> folders = new List<string>();
        public List<PoseBookmark> bookmarks = new List<PoseBookmark>();
    }
}
