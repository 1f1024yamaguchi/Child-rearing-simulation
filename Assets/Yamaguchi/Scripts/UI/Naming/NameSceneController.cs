using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// name_scene の進行役。シーンが始まったら名前パネルを開き、決まったら名前を ChildNameCarrier に預けて本編へ進む。
/// 時間の停止はしない（このシーンには GameClock が無い）。パネル側の PushPause は GameClock が無ければ何もしない。
/// </summary>
public class NameSceneController : MonoBehaviour
{
    [Tooltip("名前を決めるパネル（ChildNamePanel プレハブのインスタンス）")]
    [SerializeField] private ChildNamePanelUI panel;

    [Tooltip("名前が決まったあとに読み込む本編のシーン名。Build Settings に登録されている必要がある。")]
    [SerializeField] private string mainSceneName = "Main_test2";

    private bool loading;

    private void Start()
    {
        if (panel == null)
        {
            Debug.LogWarning("[NameSceneController] ChildNamePanelUI が未設定です。名前は「みらい」のまま本編へ進みます。", this);
            GoMain();
            return;
        }
        panel.Open(OnDecided);
    }

    private void OnDecided(string childName)
    {
        ChildNameCarrier.Set(childName);
        GoMain();
    }

    private void GoMain()
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadScene(mainSceneName);
    }
}
