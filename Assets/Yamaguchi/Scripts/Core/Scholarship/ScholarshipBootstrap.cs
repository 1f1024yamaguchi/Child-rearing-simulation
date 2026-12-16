using Maruyama.Events;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 本編シーン（EventManager があるシーン）が読み込まれたら、ScholarshipManager を「Scholarship」オブジェクトに作る。
/// シーンに手で置かなくてよい（SchoolBootstrap・LessonBootstrap と同じ考え方）。sceneLoaded は Start より前なので、セーブへの登録がロードに間に合う。
/// </summary>
public static class ScholarshipBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindFirstObjectByType<EventManager>(FindObjectsInactive.Include) == null) return;
        if (Object.FindFirstObjectByType<ScholarshipManager>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("Scholarship");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<ScholarshipManager>();
    }
}
