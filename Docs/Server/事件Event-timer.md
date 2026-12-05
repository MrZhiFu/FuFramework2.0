# 事件
事件采用派生监听器方式：自定义类型继承 `EventListener<T>`，重写 `HandleEvent` 处理回调；监听器类型必须以 `EventListener` 结尾，并用 `[Event(EventId.Xxx)]` 标注监听的事件，运行时由 `HotfixManager.FindListeners` 按事件 ID 查找。需要注意，`EventListener` 的泛型参数必须是事件所属 Entity 对应的 Agent，否则会出现类型转换失败。
```csharp
[Event(EventId.SessionRemove)]
internal sealed class SessionRemoveEventListener : EventListener<PlayerComponentAgent>
{
    protected override Task HandleEvent(PlayerComponentAgent agent, GameEventArgs gameEventArgs)
    {
        return agent.OnLogout();
    }
}
```

# Timer或Schedule
```csharp
public override async Task Active()
{
    await base.Active();
    WithCronExpression<CrossDayTimeHandler>("0 0 0 * * ? *");
}

class CrossDayTimeHandler : TimerHandler<ServerComponentAgent>
{
    protected override async Task HandleTimer(ServerComponentAgent agent, GameEventArgs gameEventArgs)
    {
        //排除时间精度问题,Quartz可能产生1,2毫秒误差
        await Task.Delay(100);
        _ = agent.CheckCrossDay();
    }
}
```