namespace Escape.Net
{
    /// <summary>
    /// 测试用：每按一次在 0 和 1 之间切换自己的隐藏选择并提交。
    /// 对方看不到；主机按 F9 公布后两人才能看到双方的值。
    /// </summary>
    public class PrivateChoiceTerminal : Interactable
    {
        [UnityEngine.SerializeField] string m_Key = "test";

        void Reset() => m_Prompt = "切换隐藏选择";

        public override string Prompt
        {
            get
            {
                var pc = PrivateChoices.Instance;
                var mine = pc != null && pc.TryGetMine(m_Key, out var v) ? v.ToString() : "未提交";
                return $"{m_Prompt}（我的当前值：{mine}）";
            }
        }

        public override void Interact()
        {
            var pc = PrivateChoices.Instance;
            if (pc == null) return;
            var next = pc.TryGetMine(m_Key, out var v) && v == 1 ? 0 : 1;
            pc.Submit(m_Key, next);
        }
    }
}
