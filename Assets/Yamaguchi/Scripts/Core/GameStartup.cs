using System.Collections;
using UnityEngine;

/// <summary>
/// 本編シーンの GameManager に付ける。タイトルから渡された GameLaunchRequest を見て、
/// Continue なら指定の枠をロードし、NewGame なら name_scene で決めた名前を子どもに入れる。
///
/// なぜ1フレーム待つか：
/// 参加者（ISaveParticipant）は OnEnable で Register するので、シーンが読み込まれた時点で全員そろっている。
/// ただし他の部品の Start（食事の最初の選択、初期値の設定など）はどの順で呼ばれるか決まっていないので、
/// Start の中で Load すると「ロードのあとに Start が初期値で上書きする」おそれがある。
/// そこで Start では時間を止めて1フレーム待ち、全員の Start が終わってから Load する。
/// </summary>
public class GameStartup : MonoBehaviour
{
    private IEnumerator Start()
    {
        // GameLaunchRequest は1回だけ読む（Consume で None に戻るため、他で読まない）
        var mode = GameLaunchRequest.Consume(out var slot);

        if (mode == GameLaunchRequest.Mode.Continue)
        {
            // ─── 続きから：1フレーム待ってからロード ───
            ChildNameCarrier.Clear();   // 名前画面で預かった名前が残っていても使わない
            bool paused = false;
            if (GameClock.I != null)
            {
                GameClock.I.PushPause();
                paused = true;
            }

            yield return null;   // 全員の Start が終わるのを待つ

            try
            {
                if (!SaveSystem.Load(slot))
                {
                    Debug.LogWarning($"[GameStartup] {slot} 枠をロードできなかったので、初期値のまま始めます。");
                }
            }
            finally
            {
                if (paused && GameClock.I != null) GameClock.I.PopPause();
            }
        }
        else
        {
            // ─── 最初から（またはエディタで本編を直接再生）：name_scene で決めた名前があれば子どもに入れる ───
            yield return null;   // 全員の Start が終わるのを待つ

            if (ChildNameCarrier.TryConsume(out var childName))
            {
                if (Household.I != null && Household.I.Child != null) Household.I.Child.SetDisplayName(childName);
                else Debug.LogWarning("[GameStartup] Household / Child が見つからないので、名前を入れられませんでした。");
            }
            // 名前が無い（本編を直接再生した）ときは、シーンの既定の名前のまま始める
        }
    }
}
