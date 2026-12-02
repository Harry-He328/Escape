namespace Escape.Net
{
    /// <summary>
    /// 触发时完成指定的事件（例如 B 走进公司大门 → 完成"进入公司"）。
    /// 触发方式见 LevelTrigger；完成哪个事件由 Event 指定。只有该事件正在进行时才生效。
    /// </summary>
    public class CompleteEvent : LevelTrigger
    {
        protected override void OnFire()
        {
            if (Event != null) Event.Complete();
        }
    }
}
