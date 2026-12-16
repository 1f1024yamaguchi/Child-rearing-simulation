using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// メニュー「子育て → 数値の調整」。
/// 進路・職業・家庭の結末・成長と家出の数値と文言を1つのウィンドウで調整する。
/// このクラスはタブの切り替えだけを持ち、各タブの中身は ITuningTab の実装クラスに任せる。
/// </summary>
public class TuningWindow : EditorWindow
{
    private readonly List<ITuningTab> tabs = new List<ITuningTab>();
    private string[] tabTitles = System.Array.Empty<string>();
    private int selectedTab = 0;
    private Vector2 scrollPos;

    [MenuItem("子育て/数値の調整")]
    private static void Open()
    {
        var w = GetWindow<TuningWindow>("数値の調整");
        w.minSize = new Vector2(560f, 460f);
    }

    private void OnEnable()
    {
        // タブを足すときはクラスを1つ作り、ここに1行足すだけ
        tabs.Clear();
        tabs.Add(new TuningPathTab());
        tabs.Add(new TuningCareerTab());
        tabs.Add(new TuningEndingTab());
        tabs.Add(new TuningGrowthTab());
        tabs.Add(new TuningSenmonFeeTab());

        tabTitles = new string[tabs.Count];
        for (int i = 0; i < tabs.Count; i++)
        {
            tabTitles[i] = tabs[i].Title;
            tabs[i].OnEnable();
        }
        selectedTab = Mathf.Clamp(selectedTab, 0, Mathf.Max(0, tabs.Count - 1));

        EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        EditorSceneManager.sceneOpened += HandleSceneOpened;
        EditorSceneManager.sceneClosed += HandleSceneClosed;
        EditorSceneManager.newSceneCreated += HandleNewSceneCreated;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
        EditorSceneManager.sceneOpened -= HandleSceneOpened;
        EditorSceneManager.sceneClosed -= HandleSceneClosed;
        EditorSceneManager.newSceneCreated -= HandleNewSceneCreated;
    }

    private void HandlePlayModeChanged(PlayModeStateChange _)
    {
        TuningUi.PruneCache();
        Repaint();
    }

    private void HandleSceneOpened(Scene _, OpenSceneMode __)
    {
        TuningUi.PruneCache();
        Repaint();
    }

    private void HandleSceneClosed(Scene _)
    {
        TuningUi.PruneCache();
        Repaint();
    }

    private void HandleNewSceneCreated(Scene _, NewSceneSetup __, NewSceneMode ___)
    {
        TuningUi.PruneCache();
        Repaint();
    }

    private void OnGUI()
    {
        if (tabs.Count == 0) return;

        EditorGUILayout.Space(4);
        int nextTab = GUILayout.Toolbar(selectedTab, tabTitles);
        if (nextTab != selectedTab)
        {
            selectedTab = nextTab;
            scrollPos = Vector2.zero;
            GUI.FocusControl(null);
        }

        EditorGUILayout.Space(6);

        using (var sv = new EditorGUILayout.ScrollViewScope(scrollPos))
        {
            scrollPos = sv.scrollPosition;
            tabs[selectedTab].Draw();
        }
    }
}
