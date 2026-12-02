using UnityEngine;

/// <summary>
/// デバッグ用。Enabled が ON の間、毎日の日次通知で子どものストレスが Cap を超えないように抑える。
/// シーンには置かず、DebugTools.Ensure() で DebugAutoPilot・DebugTimeJump と同じ GameObject に付ける。
/// </summary>
public class DebugStressCap : MonoBehaviour
{
    public static DebugStressCap I { get; private set; }

    [Header("子ストレス上限")]
    [Tooltip("ON の間、子どものストレスが上限を超えないよう毎日抑える")]
    [SerializeField] private bool enabledCap = false;

    [Tooltip("子どものストレスの上限（既定 80。家出の限界 91 より下、体調が下がる 70 より上）")]
    [Range(0, 100)]
    [SerializeField] private int cap = 80;

    private DayTicker subscribedTicker;

    public bool Enabled { get => enabledCap; set => enabledCap = value; }
    public int Cap { get => cap; set => cap = Mathf.Clamp(value, 0, 100); }

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(this);
            return;
        }
        I = this;
    }

    private void OnEnable()
    {
        EnsureSubscribed();
    }

    private void Update()
    {
        // シーン再読み込みなどで DayTicker が入れ替わった場合にも追従する
        if (subscribedTicker != DayTicker.I)
        {
            EnsureSubscribed();
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (I == this) I = null;
    }

    private void EnsureSubscribed()
    {
        if (subscribedTicker == DayTicker.I && subscribedTicker != null) return;
        Unsubscribe();
        if (DayTicker.I != null)
        {
            subscribedTicker = DayTicker.I;
            subscribedTicker.OnDayPassed += HandleDayPassed;
        }
    }

    private void Unsubscribe()
    {
        if (subscribedTicker != null)
        {
            subscribedTicker.OnDayPassed -= HandleDayPassed;
            subscribedTicker = null;
        }
    }

    private void HandleDayPassed(int day)
    {
        if (!enabledCap) return;
        if (Household.I == null || Household.I.Child == null) return;

        // ChildGrowthSystem も同じ OnDayPassed を購読しているため、実行順によっては
        // 同じ日のうちに一時的に Cap を少し超えることがある。
        // 家出の限界（91）には届かない差であり、翌日また Cap に戻るのでこれは許容する。
        var child = Household.I.Child;
        if (child.Stress > cap)
        {
            child.SetStress(cap);
        }
    }
}
