/// <summary>
/// できごとの記録（LifeLogEntry）を生み出す元のインターフェース（antigravity-life-recorder.md 1.3）。
/// 1つ＝1クラスで作り、LifeLogSourceRegistry に登録する。
/// </summary>
public interface ILifeLogSource
{
    /// <summary>通知の購読を始める（前回の一覧の初期化もここで行う）。</summary>
    void Attach(LifeRecorder recorder);

    /// <summary>購読をやめる（必ず全部解除する）。</summary>
    void Detach();
}
