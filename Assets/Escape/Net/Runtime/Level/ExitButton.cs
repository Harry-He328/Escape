namespace Escape.Net
{
    /// <summary>出口按钮：A、B 各有一个，两人在 0.5 秒内各按一下才开门。</summary>
    public class ExitButton : Interactable
    {
        void Reset() => m_Prompt = "Press the exit button";

        public override bool CanInteract(out string reason)
        {
            if (!base.CanInteract(out reason)) return false;
            var exit = ExitSync.Instance;
            if (exit == null) { reason = ""; return false; }
            if (exit.IsOpened) { reason = "The exit is open"; return false; }
            if (exit.IsLocked) { reason = "The exit is still locked"; return false; }
            return true;
        }

        public override void Interact()
        {
            if (ExitSync.Instance != null) ExitSync.Instance.Press();
        }
    }
}
