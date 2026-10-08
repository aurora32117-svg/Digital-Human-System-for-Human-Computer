using UnityEngine;

// Select a facial preset on BerniceSixExpressions, or enable the silent speech demo.
public sealed class BernicePlayback : MonoBehaviour
{
    [Tooltip("Enable the included 12 second silent speech animation.")]
    public bool speakingDemo;

    private Animator animator;
    private BerniceSixExpressions expressions;
    private bool previous;

    private void Start()
    {
        animator = GetComponentInChildren<Animator>(true);
        expressions = GetComponent<BerniceSixExpressions>();

        Apply();
    }

    private void Update()
    {
        if (previous != speakingDemo)
        {
            Apply();
        }
    }

    private void Apply()
    {
        // 正常模式下启用表情系统
        if (expressions)
        {
            expressions.enabled = !speakingDemo;
        }

        if (animator)
        {
            // Animator 始终保持开启
            animator.enabled = true;

            animator.applyRootMotion = false;

            // 只有 speakingDemo 开启时，才播放 SilentExplanation
            if (speakingDemo)
            {
                animator.Play("SilentExplanation", 0, 0f);
            }
        }

        // 非 Demo 模式下，清除旧的 BlendShape
        if (!speakingDemo)
        {
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null)
                    continue;

                for (int i = 0; i < renderer.sharedMesh.blendShapeCount; i++)
                {
                    renderer.SetBlendShapeWeight(i, 0f);
                }
            }
        }

        previous = speakingDemo;
    }
}