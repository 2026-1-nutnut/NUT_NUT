public abstract class State<TOwner>
{
    protected State(TOwner owner)
    {
        Owner = owner;
    }

    public TOwner Owner { get; }
    public StateMachine<TOwner> Machine { get; internal set; }
    public virtual string Name => GetType().Name;

    public virtual void Enter(State<TOwner> previous) { }
    public virtual void Tick(float deltaTime) { }
    public virtual void Exit(State<TOwner> next) { }
}
