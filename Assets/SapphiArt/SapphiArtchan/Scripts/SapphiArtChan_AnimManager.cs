using System.Collections;
using UnityEngine;

public class SapphiArtChan_AnimManager : MonoBehaviour
{
    private Animator _SapphiArtChanAnimator;
    private Coroutine animResetCoroutine; // 用于自动切回 neutral 的协程

    private SkinnedMeshRenderer _SapphiArtChanRenderer_Face;
    private SkinnedMeshRenderer _SapphiArtChanRenderer_Brow;
    private SkinnedMeshRenderer _SapphiArtChanRenderer_BottomTeeth;
    private SkinnedMeshRenderer _SapphiArtChanRenderer_Tongue;
    private SkinnedMeshRenderer _SapphiArtChanRenderer_TopTeeth;

    // 缓存动态查找到的 BlendShape 索引
    private int index_Eye_L_Happy = -1;
    private int index_Eye_R_Happy = -1;
    private int index_Eye_L_Wide = -1;
    private int index_Eye_R_Wide = -1;
    private int index_Eye_L_Closed = -1;
    private int index_Eye_R_Closed = -1;

    private int index_Mouth_Sad = -1;
    private int index_Mouth_Puff = -1;
    private int index_Mouth_Smile = -1;

    private int index_Brow_Up_L = -1;
    private int index_Brow_Up_R = -1;
    private int index_Brow_Anger_L = -1;
    private int index_Brow_Anger_R = -1;
    private int index_Brow_Sad_L = -1;
    private int index_Brow_Sad_R = -1;

    [Header("自动情绪设置")]
    [SerializeField] private bool _useAutomaticEmotion = false;
    [SerializeField] private float emotionTransitionSpeed = 120f;

    [Header("动作自动切回 Idle 的持续时间（秒）")]
    [SerializeField] private float actionDuration = 2.5f; // 可根据动作实际长度在 Inspector 中调整

    // 权重变量
    private float _SapphiArtChanFacial_Eye_L_Happy = 0f;
    private float _SapphiArtChanFacial_Eye_R_Happy = 0f;
    private float _SapphiArtChanFacial_Eye_L_Closed = 0f;
    private float _SapphiArtChanFacial_Eye_R_Closed = 0f;
    private float _SapphiArtChanFacial_Eye_L_Wide = 0f;
    private float _SapphiArtChanFacial_Eye_R_Wide = 0f;

    private float _SapphiArtChanFacial_Mouth_Sad = 0f;
    private float _SapphiArtChanFacial_Mouth_Puff = 0f;
    private float _SapphiArtChanFacial_Mouth_Smile = 0f;

    private float _SapphiArtChanFacial_Eyebrow_L_Up = 0f;
    private float _SapphiArtChanFacial_Eyebrow_R_Up = 0f;
    private float _SapphiArtChanFacial_Eyebrow_L_Angry = 0f;
    private float _SapphiArtChanFacial_Eyebrow_R_Angry = 0f;
    private float _SapphiArtChanFacial_Eyebrow_L_Sad = 0f;
    private float _SapphiArtChanFacial_Eyebrow_R_Sad = 0f;

    // 自动情绪目标值
    private float targetEyeHappyL, targetEyeHappyR;
    private float targetEyeClosedL, targetEyeClosedR;
    private float targetEyeWideL, targetEyeWideR;

    private float targetBrowUpL, targetBrowUpR;
    private float targetBrowAngryL, targetBrowAngryR;
    private float targetBrowSadL, targetBrowSadR;

    private float targetMouthSad, targetMouthPuff, targetMouthSmile;

    void Start()
    {
        _SapphiArtChanAnimator = GetComponent<Animator>();

        Transform[] children = GetComponentsInChildren<Transform>(true);

        foreach (Transform t in children)
        {
            if (t.name == "face")
                _SapphiArtChanRenderer_Face = t.GetComponent<SkinnedMeshRenderer>();

            if (t.name == "brow")
                _SapphiArtChanRenderer_Brow = t.GetComponent<SkinnedMeshRenderer>();

            if (t.name == "BottomTeeth")
                _SapphiArtChanRenderer_BottomTeeth = t.GetComponent<SkinnedMeshRenderer>();

            if (t.name == "tongue")
                _SapphiArtChanRenderer_Tongue = t.GetComponent<SkinnedMeshRenderer>();

            if (t.name == "TopTeeth")
                _SapphiArtChanRenderer_TopTeeth = t.GetComponent<SkinnedMeshRenderer>();
        }

        if (_SapphiArtChanRenderer_Tongue != null)
            _SapphiArtChanRenderer_Tongue.enabled = false;

        if (_SapphiArtChanRenderer_TopTeeth != null)
            _SapphiArtChanRenderer_TopTeeth.enabled = false;

        if (_SapphiArtChanAnimator == null)
            Debug.LogError("角色上没有找到 Animator 组件！");

        CacheBlendShapeIndices();
    }

    private void CacheBlendShapeIndices()
    {
        if (_SapphiArtChanRenderer_Face != null && _SapphiArtChanRenderer_Face.sharedMesh != null)
        {
            Mesh mesh = _SapphiArtChanRenderer_Face.sharedMesh;
            index_Eye_L_Happy = FindIndex(mesh, "eyeHappy_L");
            index_Eye_R_Happy = FindIndex(mesh, "eyeHappy_R");
            index_Eye_L_Wide = FindIndex(mesh, "eye_wide_L_BS");
            index_Eye_R_Wide = FindIndex(mesh, "eye_wide_R_BS");
            index_Eye_L_Closed = FindIndex(mesh, "eye_close_L_BS");
            index_Eye_R_Closed = FindIndex(mesh, "eye_close_R_BS");

            index_Mouth_Sad = FindIndex(mesh, "sad_BS");
            index_Mouth_Puff = FindIndex(mesh, "Puff_BS");
            index_Mouth_Smile = FindIndex(mesh, "smile_BS");
        }

        if (_SapphiArtChanRenderer_Brow != null && _SapphiArtChanRenderer_Brow.sharedMesh != null)
        {
            Mesh mesh = _SapphiArtChanRenderer_Brow.sharedMesh;
            index_Brow_Up_L = FindIndex(mesh, "brow_Up_L");
            index_Brow_Up_R = FindIndex(mesh, "brow_Up_R");
            index_Brow_Anger_L = FindIndex(mesh, "brow_anger_L");
            index_Brow_Anger_R = FindIndex(mesh, "brow_anger_R");
            index_Brow_Sad_L = FindIndex(mesh, "brow_sad_L");
            index_Brow_Sad_R = FindIndex(mesh, "brow_sad_R");
        }
    }

    private int FindIndex(Mesh mesh, string keyword)
    {
        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            if (mesh.GetBlendShapeName(i).Contains(keyword))
            {
                return i;
            }
        }
        return -1;
    }

    // ================= 核心：纯代码控制动作切换与强制刷新 =================
    public void PlayAnimationByKeyword(string textContent)
    {
        if (string.IsNullOrEmpty(textContent)) return;

        Debug.Log("收到用于匹配动作的文本：" + textContent);

        textContent = textContent.ToLower();
        string targetAnim = "neutral";

        if (textContent.Contains("你好") || textContent.Contains("嗨") || textContent.Contains("挥手") || textContent.Contains("哈喽"))
        {
            targetAnim = "Waving";
        }
        else if (textContent.Contains("谢谢") || textContent.Contains("抱歉") || textContent.Contains("不好意思") || textContent.Contains("对不起"))
        {
            targetAnim = "Bowing";
        }
        else if (textContent.Contains("同意") || textContent.Contains("好") || textContent.Contains("可以") || textContent.Contains("没问题"))
        {
            targetAnim = "agree";
        }
        else if (textContent.Contains("思考") || textContent.Contains("为什么") || textContent.Contains("怎么") || textContent.Contains("分析"))
        {
            targetAnim = "thinking";
        }

        // 1. 如果之前有正在倒计时回正的协程，先停掉它
        if (animResetCoroutine != null)
        {
            StopCoroutine(animResetCoroutine);
            animResetCoroutine = null;
        }

        if (_SapphiArtChanAnimator != null)
        {
            // 2. 【强制刷新】：每次触发新动作前，先瞬间切回 neutral，确保能重新触发播放
            _SapphiArtChanAnimator.Play("neutral");

            // 3. 如果目标不是 neutral，则播放目标动作，并开启自动回正计时
            if (targetAnim != "neutral")
            {
                _SapphiArtChanAnimator.Play(targetAnim);
                animResetCoroutine = StartCoroutine(ResetAnimationRoutine(actionDuration));
                Debug.Log("【代码强行切到动作】：" + targetAnim);
            }
            else
            {
                Debug.Log("【代码保持 Idle 状态】");
            }
        }
    }

    private IEnumerator ResetAnimationRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        // 4. 动作时间一到，代码强行切回 neutral 状态
        if (_SapphiArtChanAnimator != null)
        {
            _SapphiArtChanAnimator.Play("neutral");
        }
        animResetCoroutine = null;

        Debug.Log("【动作播放完毕】已由代码自动切回 neutral (Idle) 状态。");
    }

    // ================= 情绪与面部控制 =================
    public void SetEmotion(string emotion)
    {
        if (string.IsNullOrWhiteSpace(emotion))
            emotion = "Neutral";

        _useAutomaticEmotion = true;

        targetEyeHappyL = targetEyeHappyR = 0f;
        targetEyeClosedL = targetEyeClosedR = 0f;
        targetEyeWideL = targetEyeWideR = 0f;

        targetBrowUpL = targetBrowUpR = 0f;
        targetBrowAngryL = targetBrowAngryR = 0f;
        targetBrowSadL = targetBrowSadR = 0f;

        targetMouthSad = targetMouthPuff = targetMouthSmile = 0f;

        switch (emotion.Trim().ToLowerInvariant())
        {
            case "happy":
                targetEyeHappyL = 70f;
                targetEyeHappyR = 70f;
                targetMouthSmile = 100f;
                break;

            case "thinking":
                targetBrowUpL = 25f;
                targetBrowUpR = 15f;
                targetEyeWideL = 10f;
                targetEyeWideR = 10f;
                break;

            case "sad":
                targetBrowSadL = 35f;
                targetBrowSadR = 35f;
                targetMouthSad = 45f;
                break;

            case "angry":
                targetBrowAngryL = 40f;
                targetBrowAngryR = 40f;
                break;

            case "neutral":
            default:
                break;
        }
    }

    void SmoothEmotion()
    {
        if (!_useAutomaticEmotion) return;

        float step = emotionTransitionSpeed * Time.deltaTime;

        _SapphiArtChanFacial_Eye_L_Happy = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_L_Happy, targetEyeHappyL, step);
        _SapphiArtChanFacial_Eye_R_Happy = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_R_Happy, targetEyeHappyR, step);
        _SapphiArtChanFacial_Eye_L_Closed = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_L_Closed, targetEyeClosedL, step);
        _SapphiArtChanFacial_Eye_R_Closed = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_R_Closed, targetEyeClosedR, step);
        _SapphiArtChanFacial_Eye_L_Wide = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_L_Wide, targetEyeWideL, step);
        _SapphiArtChanFacial_Eye_R_Wide = Mathf.MoveTowards(_SapphiArtChanFacial_Eye_R_Wide, targetEyeWideR, step);

        _SapphiArtChanFacial_Eyebrow_L_Up = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_L_Up, targetBrowUpL, step);
        _SapphiArtChanFacial_Eyebrow_R_Up = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_R_Up, targetBrowUpR, step);
        _SapphiArtChanFacial_Eyebrow_L_Angry = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_L_Angry, targetBrowAngryL, step);
        _SapphiArtChanFacial_Eyebrow_R_Angry = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_R_Angry, targetBrowAngryR, step);
        _SapphiArtChanFacial_Eyebrow_L_Sad = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_L_Sad, targetBrowSadL, step);
        _SapphiArtChanFacial_Eyebrow_R_Sad = Mathf.MoveTowards(_SapphiArtChanFacial_Eyebrow_R_Sad, targetBrowSadR, step);

        _SapphiArtChanFacial_Mouth_Sad = Mathf.MoveTowards(_SapphiArtChanFacial_Mouth_Sad, targetMouthSad, step);
        _SapphiArtChanFacial_Mouth_Puff = Mathf.MoveTowards(_SapphiArtChanFacial_Mouth_Puff, targetMouthPuff, step);
        _SapphiArtChanFacial_Mouth_Smile = Mathf.MoveTowards(_SapphiArtChanFacial_Mouth_Smile, targetMouthSmile, step);
    }

    void SetFacial()
    {
        if (_SapphiArtChanRenderer_Face == null || _SapphiArtChanRenderer_Brow == null)
            return;

        if (index_Eye_L_Happy >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_L_Happy, _SapphiArtChanFacial_Eye_L_Happy);
        if (index_Eye_R_Happy >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_R_Happy, _SapphiArtChanFacial_Eye_R_Happy);
        if (index_Eye_L_Closed >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_L_Closed, _SapphiArtChanFacial_Eye_L_Closed);
        if (index_Eye_R_Closed >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_R_Closed, _SapphiArtChanFacial_Eye_R_Closed);
        if (index_Eye_L_Wide >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_L_Wide, _SapphiArtChanFacial_Eye_L_Wide);
        if (index_Eye_R_Wide >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Eye_R_Wide, _SapphiArtChanFacial_Eye_R_Wide);

        if (index_Brow_Up_L >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Up_L, _SapphiArtChanFacial_Eyebrow_L_Up);
        if (index_Brow_Up_R >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Up_R, _SapphiArtChanFacial_Eyebrow_R_Up);
        if (index_Brow_Anger_L >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Anger_L, _SapphiArtChanFacial_Eyebrow_L_Angry);
        if (index_Brow_Anger_R >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Anger_R, _SapphiArtChanFacial_Eyebrow_R_Angry);
        if (index_Brow_Sad_L >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Sad_L, _SapphiArtChanFacial_Eyebrow_L_Sad);
        if (index_Brow_Sad_R >= 0) _SapphiArtChanRenderer_Brow.SetBlendShapeWeight(index_Brow_Sad_R, _SapphiArtChanFacial_Eyebrow_R_Sad);

        if (index_Mouth_Sad >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Mouth_Sad, _SapphiArtChanFacial_Mouth_Sad);
        if (index_Mouth_Puff >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Mouth_Puff, _SapphiArtChanFacial_Mouth_Puff);
        if (index_Mouth_Smile >= 0) _SapphiArtChanRenderer_Face.SetBlendShapeWeight(index_Mouth_Smile, _SapphiArtChanFacial_Mouth_Smile);
    }

    void LateUpdate()
    {
        SmoothEmotion();
        SetFacial();
    }
}