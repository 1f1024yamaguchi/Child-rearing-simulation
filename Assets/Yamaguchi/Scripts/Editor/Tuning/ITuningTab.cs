/// <summary>
/// 数値の調整ウィンドウ（TuningWindow）の1タブ分のインターフェース。
/// タブを追加するときは、このインターフェースを実装したクラスを1つ作り、
/// TuningWindow のタブリストに1行足すだけで済む。
/// </summary>
public interface ITuningTab
{
    string Title { get; }
    void OnEnable();
    void Draw();
}
