using System.Collections;
using UnityEngine;

public class BerniceController : MonoBehaviour
{
    [Header("Animator")]
    [SerializeField] private Animator animator;

    [Header("Animation States")]
    [SerializeField] private string idleState = "Idle_generic";
    [SerializeField] private string wavingState = "waving";
    [SerializeField] private string bowingState = "bowing";

    [Header("Action Duration")]
    [SerializeField] private float wavingDuration = 2f;
    [SerializeField] private float bowingDuration = 2f;

    [Header("Transition")]
    [SerializeField] private float transitionTime = 0.25f;

    private Coroutine actionCoroutine;

    private void Start()
    {
        // 如果没有手动拖 Animator，自动寻找子物体中的 Animator
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        // 初始状态
        SetIdle();
    }

    // =========================================================
    // Idle
    // =========================================================

    /// <summary>
    /// 切换到 Idle 状态
    /// </summary>
    public void SetIdle()
    {
        StopCurrentAction();

        PlayAnimation(idleState);
    }

    // =========================================================
    // Waving
    // =========================================================

    /// <summary>
    /// 执行挥手动作
    /// </summary>
    public void SetWaving()
    {
        StopCurrentAction();

        actionCoroutine = StartCoroutine(
            PlayAction(wavingState, wavingDuration)
        );
    }

    // =========================================================
    // Bowing
    // =========================================================

    /// <summary>
    /// 执行鞠躬动作
    /// </summary>
    public void SetBowing()
    {
        StopCurrentAction();

        actionCoroutine = StartCoroutine(
            PlayAction(bowingState, bowingDuration)
        );
    }

    // =========================================================
    // 播放动作
    // =========================================================

    private IEnumerator PlayAction(string stateName, float duration)
    {
        // 播放指定动作
        PlayAnimation(stateName);

        // 等待动作持续时间
        yield return new WaitForSeconds(duration);

        actionCoroutine = null;

        // 动作结束后回到 Idle
        SetIdle();
    }

    // =========================================================
    // Animator 播放
    // =========================================================

    private void PlayAnimation(string stateName)
    {
        if (animator == null)
        {
            Debug.LogWarning("BerniceController：没有找到 Animator！");
            return;
        }

        if (string.IsNullOrEmpty(stateName))
        {
            Debug.LogWarning("BerniceController：动画状态名称为空！");
            return;
        }

        // 检查 Animator 中是否存在这个 State
        if (!HasState(stateName))
        {
            Debug.LogWarning(
                "BerniceController：Animator 中找不到状态："
                + stateName
            );

            return;
        }

        animator.CrossFade(
            stateName,
            transitionTime
        );
    }

    // =========================================================
    // 检查 Animator State
    // =========================================================

    private bool HasState(string stateName)
    {
        if (animator == null)
            return false;

        int hash = Animator.StringToHash(stateName);

        return animator.HasState(0, hash);
    }

    // =========================================================
    // 停止当前动作
    // =========================================================

    private void StopCurrentAction()
    {
        if (actionCoroutine != null)
        {
            StopCoroutine(actionCoroutine);
            actionCoroutine = null;
        }
    }
}