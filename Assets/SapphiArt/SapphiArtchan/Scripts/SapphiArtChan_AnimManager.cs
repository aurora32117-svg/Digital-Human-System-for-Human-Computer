using UnityEngine;

public class SapphiArtChan_AnimManager : MonoBehaviour
{
    private Animator _SapphiArtChanAnimator;
    private string _SapphiArtChanAnimation = "neutral";
    private string _SapphiArtChanLastAnimation = null;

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

    // ================= 核心：根据关键词切动作 =================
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

        if (_SapphiArtChanAnimation != targetAnim)
        {
            _SapphiArtChanLastAnimation = _SapphiArtChanAnimation;
            _SapphiArtChanAnimation = targetAnim;
            SetAnimation();
        }
    }

    void SetAllAnimationFlagsToFalse()
    {
        if (_SapphiArtChanAnimator == null) return;

        _SapphiArtChanAnimator.SetBool("param_toidle", false);
        _SapphiArtChanAnimator.SetBool("param_toagree", false);
        _SapphiArtChanAnimator.SetBool("param_tothinking", false);
        _SapphiArtChanAnimator.SetBool("param_towaving", false);
        _SapphiArtChanAnimator.SetBool("param_tobowing", false);
    }

    void SetAnimation()
    {
        if (_SapphiArtChanAnimator == null) return;

        SetAllAnimationFlagsToFalse();

        switch (_SapphiArtChanAnimation)
        {
            case "neutral":
                _SapphiArtChanAnimator.SetBool("param_toidle", true);
                break;
            case "agree":
                _SapphiArtChanAnimator.SetBool("param_toagree", true);
                break;
            case "thinking":
                _SapphiArtChanAnimator.SetBool("param_tothinking", true);
                break;
            case "Waving":
                _SapphiArtChanAnimator.SetBool("param_towaving", true);
                break;
            case "Bowing":
                _SapphiArtChanAnimator.SetBool("param_tobowing", true);
                break;
        }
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

        // 口型完全交由 uLipSync 处理，这里绝不干涉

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