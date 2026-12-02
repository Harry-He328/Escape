using UnityEngine;

namespace Escape.Net
{
    /// <summary>
    /// 在事件进行中更新任务栏，例如卡住一段时间后给出更具体的提示，或走进某个区域后换任务。
    /// 触发方式见 LevelTrigger。同一次关卡加载中只生效一次。
    ///
    /// 提示文字只写游戏确实知道的事实（位置、时间、有没有发信号），不要预设或解读玩家按了什么。
    /// </summary>
    public class TaskUpdate : LevelTrigger
    {
        [Header("A 的任务")]
        [SerializeField] TaskBoard.Change m_ChangeA = TaskBoard.Change.Keep;
        [TextArea(1, 3)] [SerializeField] string m_TextA = "";

        [Header("B 的任务")]
        [SerializeField] TaskBoard.Change m_ChangeB = TaskBoard.Change.Keep;
        [TextArea(1, 3)] [SerializeField] string m_TextB = "";

        bool m_Fired;

        protected override void OnFire()
        {
            if (m_Fired || TaskBoard.Instance == null) return;
            m_Fired = true;
            TaskBoard.Instance.Apply(m_ChangeA, m_TextA, m_ChangeB, m_TextB);
        }
    }
}
