using System;
using System.Collections.Generic;
using NUnit.Framework;

public class StateMachineTests
{
    private sealed class Owner
    {
        public readonly List<string> Calls = new List<string>();
    }

    private abstract class Probe : State<Owner>
    {
        protected Probe(Owner owner) : base(owner) { }
        public Action<State<Owner>> EnterAction;
        public Action<State<Owner>> ExitAction;
        public Action<float> TickAction;
        public State<Owner> EnterArgument;
        public State<Owner> ExitArgument;
        public float LastDelta;

        public override void Enter(State<Owner> previous)
        {
            EnterArgument = previous;
            Owner.Calls.Add(Name + ".Enter");
            EnterAction?.Invoke(previous);
        }

        public override void Exit(State<Owner> next)
        {
            ExitArgument = next;
            Owner.Calls.Add(Name + ".Exit");
            ExitAction?.Invoke(next);
        }

        public override void Tick(float deltaTime)
        {
            LastDelta = deltaTime;
            Owner.Calls.Add(Name + ".Tick");
            TickAction?.Invoke(deltaTime);
        }
    }

    private sealed class A : Probe { public A(Owner owner) : base(owner) { } }
    private sealed class B : Probe { public B(Owner owner) : base(owner) { } }
    private sealed class C : Probe { public C(Owner owner) : base(owner) { } }
    private sealed class Named : Probe
    {
        public Named(Owner owner) : base(owner) { }
        public override string Name => "Custom Name";
    }

    private Owner owner;
    private StateMachine<Owner> machine;
    private A a;
    private B b;
    private C c;

    [SetUp]
    public void SetUp()
    {
        owner = new Owner();
        machine = new StateMachine<Owner>();
        a = new A(owner);
        b = new B(owner);
        c = new C(owner);
        machine.Register(a);
        machine.Register(b);
        machine.Register(c);
        machine.OnStateChanged += (previous, current) =>
        {
            Assert.That(machine.Current, Is.SameAs(current));
            Assert.That(machine.Previous, Is.SameAs(previous));
            owner.Calls.Add("event:" + (previous?.Name ?? "null") + ">" + current.Name);
        };
    }

    [Test]
    public void BeforeStart_PropertiesAreEmpty()
    {
        Assert.That(machine.Current, Is.Null);
        Assert.That(machine.Previous, Is.Null);
        Assert.That(machine.CurrentStateName, Is.Empty);
        Assert.That(a.Owner, Is.SameAs(owner));
        Assert.That(a.Machine, Is.SameAs(machine));
    }

    [Test]
    public void Start_EntersWithNullThenRaisesInitialEvent()
    {
        machine.Start<A>();
        Assert.That(a.EnterArgument, Is.Null);
        Assert.That(machine.Current, Is.SameAs(a));
        Assert.That(machine.Previous, Is.Null);
        Assert.That(machine.CurrentStateName, Is.EqualTo("A"));
        CollectionAssert.AreEqual(new[] { "A.Enter", "event:null>A" }, owner.Calls);
    }

    [Test]
    public void ChangeState_ExitsThenEntersThenNotifiesWithCorrectArguments()
    {
        machine.Start<A>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        Assert.That(a.ExitArgument, Is.SameAs(b));
        Assert.That(b.EnterArgument, Is.SameAs(a));
        Assert.That(machine.Current, Is.SameAs(b));
        Assert.That(machine.Previous, Is.SameAs(a));
        CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "event:A>B" }, owner.Calls);
    }

    [Test]
    public void SameState_DoesNotExitEnterOrNotifyAndKeepsPrevious()
    {
        machine.Start<A>();
        machine.ChangeState<B>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        Assert.That(owner.Calls, Is.Empty);
        Assert.That(machine.Current, Is.SameAs(b));
        Assert.That(machine.Previous, Is.SameAs(a));
    }

    [Test]
    public void UnregisteredStart_ThrowsAndDoesNotConsumeStart()
    {
        Assert.Throws<InvalidOperationException>(() => machine.Start<Named>());
        machine.Start<A>();
        Assert.That(machine.Current, Is.SameAs(a));
    }

    [Test]
    public void UnregisteredChange_ThrowsWithoutChangingState()
    {
        machine.Start<A>();
        Assert.Throws<InvalidOperationException>(() => machine.ChangeState<Named>());
        Assert.That(machine.Current, Is.SameAs(a));
    }

    [Test]
    public void DuplicateRegistration_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => machine.Register(new A(owner)));
        Assert.Throws<InvalidOperationException>(() => machine.Register(a));
    }

    [Test]
    public void DoubleStart_ThrowsEvenWhenRequestedInsideInitialEnter()
    {
        a.EnterAction = previous => Assert.Throws<InvalidOperationException>(() => machine.Start<B>());
        machine.Start<A>();
        Assert.Throws<InvalidOperationException>(() => machine.Start<B>());
    }

    [Test]
    public void TickBeforeStart_DoesNothing()
    {
        machine.Tick(0.3f);
        Assert.That(owner.Calls, Is.Empty);
    }

    [Test]
    public void Tick_PassesDeltaOnlyToCurrentState()
    {
        machine.Start<A>();
        owner.Calls.Clear();
        machine.Tick(0.125f);
        Assert.That(a.LastDelta, Is.EqualTo(0.125f));
        Assert.That(b.LastDelta, Is.Zero);
        CollectionAssert.AreEqual(new[] { "A.Tick" }, owner.Calls);
    }

    [Test]
    public void InitialEnterRequest_RunsAfterInitialEvent()
    {
        a.EnterAction = previous => machine.ChangeState<B>();
        machine.Start<A>();
        CollectionAssert.AreEqual(new[] { "A.Enter", "event:null>A", "A.Exit", "B.Enter", "event:A>B" }, owner.Calls);
    }

    [Test]
    public void EnterRequest_CompletesCurrentTransitionBeforeNext()
    {
        b.EnterAction = previous => machine.ChangeState<C>();
        machine.Start<A>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "event:A>B", "B.Exit", "C.Enter", "event:B>C" }, owner.Calls);
        Assert.That(machine.Current, Is.SameAs(c));
        Assert.That(machine.Previous, Is.SameAs(b));
    }

    [Test]
    public void ExitAndEnterRequests_AreProcessedInFifoOrder()
    {
        machine.Start<A>();
        a.ExitAction = next => machine.ChangeState<C>();
        b.EnterAction = previous => machine.ChangeState<A>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "event:A>B", "B.Exit", "C.Enter", "event:B>C", "C.Exit", "A.Enter", "event:C>A" }, owner.Calls);
        Assert.That(machine.Current, Is.SameAs(a));
        Assert.That(machine.Previous, Is.SameAs(c));
    }

    [Test]
    public void ExitRequestToOutgoingState_IsEvaluatedAfterTransition()
    {
        machine.Start<A>();
        a.ExitAction = next => machine.ChangeState<A>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "event:A>B", "B.Exit", "A.Enter", "event:B>A" }, owner.Calls);
    }

    [Test]
    public void RepeatedQueuedState_IsIgnoredWhenItBecomesCurrent()
    {
        a.EnterAction = previous => { machine.ChangeState<B>(); machine.ChangeState<B>(); machine.ChangeState<C>(); };
        machine.Start<A>();
        CollectionAssert.AreEqual(new[] { "A.Enter", "event:null>A", "A.Exit", "B.Enter", "event:A>B", "B.Exit", "C.Enter", "event:B>C" }, owner.Calls);
    }

    [Test]
    public void EventRequest_IsQueuedUntilAllCurrentListenersFinish()
    {
        machine.OnStateChanged += (previous, current) => { if (current == b) machine.ChangeState<C>(); };
        machine.OnStateChanged += (previous, current) => owner.Calls.Add("listener:" + current.Name);
        machine.Start<A>();
        owner.Calls.Clear();
        machine.ChangeState<B>();
        CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "event:A>B", "listener:B", "B.Exit", "C.Enter", "event:B>C", "listener:C" }, owner.Calls);
    }

    [Test]
    public void TickRequest_ChangesStateImmediately()
    {
        a.TickAction = dt => machine.ChangeState<B>();
        machine.Start<A>();
        machine.Tick(0.2f);
        Assert.That(machine.Current, Is.SameAs(b));
        Assert.That(b.LastDelta, Is.Zero);
    }

    [Test]
    public void CurrentName_UsesVirtualNameAndPreviousTracksEveryTransition()
    {
        var named = new Named(owner);
        machine.Register(named);
        machine.Start<A>();
        machine.ChangeState<Named>();
        Assert.That(machine.CurrentStateName, Is.EqualTo("Custom Name"));
        Assert.That(machine.Previous, Is.SameAs(a));
        machine.ChangeState<C>();
        Assert.That(machine.CurrentStateName, Is.EqualTo("C"));
        Assert.That(machine.Previous, Is.SameAs(named));
    }

    [Test]
    public void StateCannotBeReassignedToAnotherMachine()
    {
        Assert.Throws<InvalidOperationException>(() => new StateMachine<Owner>().Register(a));
        Assert.That(a.Machine, Is.SameAs(machine));
    }

    [Test]
    public void NullRegistrationAndChangeBeforeStart_AreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => machine.Register(null));
        Assert.Throws<InvalidOperationException>(() => machine.ChangeState<A>());
    }
}
