using System;
using System.Collections.Generic;

public class StateMachine<TOwner>
{
    private readonly Dictionary<Type, State<TOwner>> states = new Dictionary<Type, State<TOwner>>();
    private readonly Queue<State<TOwner>> pending = new Queue<State<TOwner>>();
    private bool started;
    private bool transitioning;

    public State<TOwner> Current { get; private set; }
    public State<TOwner> Previous { get; private set; }
    public string CurrentStateName => Current?.Name ?? string.Empty;
    public event Action<State<TOwner>, State<TOwner>> OnStateChanged;

    public void Register(State<TOwner> state)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));
        if (states.ContainsKey(state.GetType()))
            throw new InvalidOperationException($"State {state.GetType().Name} is already registered.");
        if (state.Machine != null && state.Machine != this)
            throw new InvalidOperationException("A state instance cannot belong to multiple machines.");

        states.Add(state.GetType(), state);
        state.Machine = this;
    }

    public void Start<T>() where T : State<TOwner>
    {
        if (started)
            throw new InvalidOperationException("The state machine has already started.");

        var initial = GetRegistered<T>();
        started = true;
        Enqueue(initial);
    }

    public void ChangeState<T>() where T : State<TOwner>
    {
        var next = GetRegistered<T>();
        if (!started)
            throw new InvalidOperationException("Start the state machine before changing states.");

        Enqueue(next);
    }

    public void Tick(float deltaTime)
    {
        Current?.Tick(deltaTime);
    }

    private State<TOwner> GetRegistered<T>() where T : State<TOwner>
    {
        if (!states.TryGetValue(typeof(T), out var state))
            throw new InvalidOperationException($"State {typeof(T).Name} is not registered.");
        return state;
    }

    private void Enqueue(State<TOwner> state)
    {
        pending.Enqueue(state);
        if (transitioning)
            return;

        transitioning = true;
        try
        {
            while (pending.Count > 0)
            {
                var next = pending.Dequeue();
                if (ReferenceEquals(Current, next))
                    continue;

                var previous = Current;
                previous?.Exit(next);
                Previous = previous;
                Current = next;
                next.Enter(previous);
                OnStateChanged?.Invoke(previous, next);
            }
        }
        catch
        {
            pending.Clear();
            throw;
        }
        finally
        {
            transitioning = false;
        }
    }
}
