using System.Collections.Generic;
using UnityEngine;

// Attach to the avatar root. Disable other facial controllers on this avatar.
public sealed class BerniceSixExpressions : MonoBehaviour
{
    public enum Expression
    {
        亲切微笑,
        认真讲解,
        专注倾听,
        轻微疑问,
        温和肯定,
        结束致意
    }

    [Header("当前表情")]
    public Expression expression = Expression.亲切微笑;

    [Header("表情设置")]
    [Range(0f, 1f)]
    public float intensity = 1f;

    [Min(0.05f)]
    public float transitionSeconds = 0.45f;

    [Header("自动眨眼")]
    public bool automaticBlink = true;

    // =========================================================
    // 6 个表情对应的 BlendShape 名称
    // =========================================================

    private static readonly string[] Names =
    {
        "HOST_01_FriendlySmile",
        "HOST_02_Explaining",
        "HOST_03_Listening",
        "HOST_04_Questioning",
        "HOST_05_Reassuring",
        "HOST_06_Farewell"
    };

    // 亲切微笑时额外使用 SoftEyes
    private static readonly float[] SoftEyes =
    {
        0.65f,
        0f,
        0f,
        0f,
        0f,
        0f
    };

    // =========================================================
    // BlendShape 绑定数据
    // =========================================================

    private sealed class Binding
    {
        public SkinnedMeshRenderer renderer;

        // 6 个表情
        public int[] expressions = new int[6];

        // 6 个表情对应的眨眼修正
        public int[] blinkFix = new int[6];

        // 基础眼睛相关 BlendShape
        public int blink;
        public int arc;
        public int soft;
    }

    private readonly List<Binding> bindings = new List<Binding>();

    // 当前 6 个表情的实际权重
    private readonly float[] weights = new float[6];

    private float nextBlink;
    private float blinkStart = -100f;

    // =========================================================
    // 查找 BlendShape
    // =========================================================

    private static int Find(Mesh mesh, string name)
    {
        if (mesh == null)
            return -1;

        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            if (mesh.GetBlendShapeName(i)
                .EndsWith(name, System.StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    // =========================================================
    // 初始化
    // =========================================================

    private void OnEnable()
    {
        bindings.Clear();

        System.Array.Clear(weights, 0, weights.Length);

        foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = renderer.sharedMesh;

            if (mesh == null)
                continue;

            var b = new Binding
            {
                renderer = renderer,

                blink = Find(mesh, "PRESENTER_Blink"),
                arc = Find(mesh, "PRESENTER_BlinkArc"),
                soft = Find(mesh, "PRESENTER_SoftEyes")
            };

            
           

            for (int i = 0; i < 6; i++)
            {
                b.expressions[i] = Find(mesh, Names[i]);
                b.blinkFix[i] = Find(mesh, Names[i] + "_BlinkFix");

               
            }

           

            bindings.Add(b);
        }

        // 设置第一次眨眼时间
        nextBlink = Time.time + Random.Range(2.8f, 4.5f);
    }

    // =========================================================
    // 设置表情
    // =========================================================

    public void SetExpression(int index)
    {
        index = Mathf.Clamp(index, 0, 5);

        expression = (Expression)index;

        Debug.Log(
            "Bernice 当前表情：" +
            expression +
            " | Index：" +
            index
        );
    }

    // =========================================================
    // 6 个表情的快捷调用方法
    // =========================================================

    // 0 - 亲切微笑
    public void SetFriendlySmile()
    {
        SetExpression(0);
    }

    // 1 - 认真讲解
    public void SetExplaining()
    {
        SetExpression(1);
    }

    // 2 - 专注倾听
    public void SetListening()
    {
        SetExpression(2);
    }

    // 3 - 轻微疑问
    public void SetQuestioning()
    {
        SetExpression(3);
    }

    // 4 - 温和肯定
    public void SetReassuring()
    {
        SetExpression(4);
    }

    // 5 - 结束致意
    public void SetFarewell()
    {
        SetExpression(5);
    }

   

    private static void Set(Binding b, int index, float value)
    {
        if (index >= 0 && b.renderer != null)
        {
            b.renderer.SetBlendShapeWeight(
                index,
                100f * Mathf.Clamp01(value)
            );
        }
    }

    // =========================================================
    // 每帧更新表情和眨眼
    // =========================================================

    private void LateUpdate()
    {
        int selected = Mathf.Clamp(
            (int)expression,
            0,
            5
        );

        // 表情平滑过渡
        float alpha =
            1f -
            Mathf.Exp(
                -3f *
                Time.deltaTime /
                Mathf.Max(0.05f, transitionSeconds)
            );

        float sum = 0f;
        float soft = 0f;

        // =====================================================
        // 计算 6 个表情的权重
        // =====================================================

        for (int i = 0; i < 6; i++)
        {
            weights[i] = Mathf.Lerp(
                weights[i],
                i == selected ? intensity : 0f,
                alpha
            );

            sum += weights[i];

            soft +=
                weights[i] *
                SoftEyes[i];
        }

        // 没有明显表情时保留一点柔和眼神
        soft +=
            Mathf.Max(0f, 1f - sum) *
            0.7f;

        // =====================================================
        // 自动眨眼
        // =====================================================

        if (automaticBlink && Time.time >= nextBlink)
        {
            blinkStart = Time.time;

            nextBlink =
                Time.time +
                Random.Range(2.8f, 4.5f);
        }

        float t = Time.time - blinkStart;
        float blink = 0f;

        if (
            automaticBlink &&
            t >= 0f &&
            t < 0.32f
        )
        {
            if (t < 0.08f)
            {
                blink =
                    Mathf.SmoothStep(
                        0f,
                        1f,
                        t / 0.08f
                    );
            }
            else if (t < 0.11f)
            {
                blink = 1f;
            }
            else
            {
                blink =
                    Mathf.SmoothStep(
                        1f,
                        0f,
                        (t - 0.11f) / 0.21f
                    );
            }
        }

        // =====================================================
        // 应用到所有 SkinnedMeshRenderer
        // =====================================================

        foreach (var b in bindings)
        {
            // 6 个表情
            for (int i = 0; i < 6; i++)
            {
                Set(
                    b,
                    b.expressions[i],
                    weights[i]
                );

                // 表情对应的眨眼修正
                Set(
                    b,
                    b.blinkFix[i],
                    weights[i] * blink
                );
            }

            // 基础眨眼
            Set(
                b,
                b.blink,
                blink
            );

            // 眨眼弧线
            Set(
                b,
                b.arc,
                4f * blink * (1f - blink)
            );

            // 柔和眼神
            Set(
                b,
                b.soft,
                soft * (1f - blink)
            );
        }
    }

    // =========================================================
    // 禁用时清除所有表情
    // =========================================================

    private void OnDisable()
    {
        foreach (var b in bindings)
        {
            // 清除 6 个表情
            for (int i = 0; i < 6; i++)
            {
                Set(
                    b,
                    b.expressions[i],
                    0f
                );

                Set(
                    b,
                    b.blinkFix[i],
                    0f
                );
            }

            // 清除眨眼
            Set(
                b,
                b.blink,
                0f
            );

            Set(
                b,
                b.arc,
                0f
            );

            Set(
                b,
                b.soft,
                0f
            );
        }
    }
}