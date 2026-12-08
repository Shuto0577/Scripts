using UnityEngine;
using TMPro;

public class ExecutionUI : MonoBehaviour
{
    [Tooltip("キー名を表示するテキスト。TextMeshProでもTextMeshProUGUIでも対応できるようにTMP_Textを使用")]
    [SerializeField] private TMP_Text keyText;

    [Tooltip("対象の少し上に表示するためのオフセット")]
    public Vector3 offset = new Vector3(0, 1.5f, 0);

    private Transform _target;

    private void Awake()
    {
        if (keyText == null)
        {
            keyText = GetComponentInChildren<TMP_Text>();
        }
    }

    public void Setup(Transform target, string keyName)
    {
        _target = target;
        if (keyText != null && !string.IsNullOrEmpty(keyName))
        {
            keyText.text = keyName;
        }

        FollowTarget();
    }

    private void LateUpdate()
    {
        FollowTarget();
    }

    private void FollowTarget()
    {
        if (_target != null)
        {
            transform.position = _target.position + offset;
            transform.rotation = Quaternion.identity;
        }
    }
}
