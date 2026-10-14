using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class GameQuitController : MonoBehaviour
{
    void Update()
    {
        // 示例：按下 ESC 键时触发退出
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            QuitGame();
        }
    }

    public void QuitGame()
    {
        Debug.Log("正在退出游戏...");

        // 1. 针对打包后的发布版本（PC、移动端等正式运行环境）
        Application.Quit();

        // 2. 针对 Unity 编辑器（Editor）中测试时能够直接停止 Play 状态
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#endif
    }
}