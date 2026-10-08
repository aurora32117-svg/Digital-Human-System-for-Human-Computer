using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class BaiduSettings : MonoBehaviour
{
    #region 参数定义
    /// <summary>
    /// API Key
    /// </summary>
    [Header("填写应用的API Key")] public string m_API_key = string.Empty;
    /// <summary>
    /// Secret Key
    /// </summary>
    [Header("填写应用的Secret Key")] public string m_Client_secret = string.Empty;
    /// <summary>
    /// 是否从服务器获取token
    /// </summary>
    [SerializeField] private bool m_GetTokenFromServer = true;
    /// <summary>
    /// token值
    /// </summary>
    public string m_Token = string.Empty;
    /// <summary>
    /// 获取Token的地址
    /// </summary>
    [SerializeField] private string m_AuthorizeURL = "https://aip.baidubce.com/oauth/2.0/token";
    #endregion


    private void Awake()
    {
        if (m_GetTokenFromServer)
        {
            StartCoroutine(GetToken(GetTokenAction));
        }

    }


    /// <summary>
    /// 获取到token
    /// </summary>
    /// <param name="_token"></param>
    private void GetTokenAction(string _token)
    {
        m_Token = _token;
    }

    /// <summary>
    /// 获取token的方法
    /// </summary>
    /// <param name="_callback"></param>
    /// <returns></returns>

    private IEnumerator GetToken(System.Action<string> callback)
    {
        if (string.IsNullOrWhiteSpace(m_API_key) ||
            string.IsNullOrWhiteSpace(m_Client_secret))
        {
            Debug.LogError("请先配置百度 API Key 和 Secret Key");
            yield break;
        }

        string url =
            m_AuthorizeURL +
            "?grant_type=client_credentials" +
            "&client_id=" +
            UnityWebRequest.EscapeURL(m_API_key) +
            "&client_secret=" +
            UnityWebRequest.EscapeURL(m_Client_secret);

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 15;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    $"百度 Token 请求失败，HTTP: {request.responseCode}，" +
                    $"Error: {request.error}"
                );

                yield break;
            }

            string json = request.downloadHandler.text;

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("百度 Token 接口返回空内容");
                yield break;
            }

            TokenInfo data = null;

            try
            {
                data = JsonUtility.FromJson<TokenInfo>(json);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("Token 响应解析异常：" + ex.Message);
                yield break;
            }

            if (data == null ||
                string.IsNullOrEmpty(data.access_token))
            {
                Debug.LogError(
                    "Token 获取失败：响应中缺少 access_token。" +
                    "请检查 API 密钥、应用类型以及语音服务权限。"
                );

                yield break;
            }

            callback?.Invoke(data.access_token);

            Debug.Log("百度 Access Token 获取成功！");
        }
    }


    /// <summary>
    /// 返回的token
    /// </summary>
    [System.Serializable]
    public class TokenInfo
    {
        public string access_token = string.Empty;
    }
}