using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 플레이 모드에서만 Unity가 포커스를 잃어도 게임이 계속 돌게 한다.
/// 프로젝트 설정 Run In Background(빌드에도 적용)는 꺼 둔 채 두고, 플레이 진입 때 런타임 값만 켠다 —
/// 다른 창을 클릭할 때마다 플레이가 멈춰 자동화 도구(CLI·MCP)가 시간 초과로 끝나던 문제.
/// </summary>
[InitializeOnLoad]
public static class EditorRunInBackground
{
    static EditorRunInBackground()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Application.runInBackground = true;
        };
    }
}
