using UnityEditor;

namespace BumpAhead.EditorTools
{
    // 이 프로젝트는 2D 게임이므로 Scene 뷰를 2D로 연다
    [InitializeOnLoad]
    public static class SceneViewDefaults
    {
        static SceneViewDefaults() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            foreach (SceneView view in SceneView.sceneViews) view.in2DMode = true;
        }
    }
}
