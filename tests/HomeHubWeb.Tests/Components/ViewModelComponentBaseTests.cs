using System.ComponentModel;
using System.Windows.Input;
using Bunit;
using CommunityToolkit.Mvvm.Input;
using HomeHubWeb.Common.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace HomeHubWeb.Tests.Components;

public sealed class ViewModelComponentBaseTests : BunitContext
{
    public ViewModelComponentBaseTests() => Services.AddTransient<ProbeViewModel>();

    [Fact]
    public void 주입된_모델을_초기화_훅에서_사용하고_변경을_구독한다()
    {
        var model = new ProbeViewModel();
        Services.AddSingleton(model);

        var cut = Render<ProbeComponent>();

        Assert.Same(model, cut.Instance.Model);
        Assert.Equal(1, cut.Instance.Initializations);
        Assert.Equal(1, cut.Instance.SubscribersAtInitialization);
        Assert.Equal("1", cut.Find("output").TextContent);
    }

    [Fact]
    public async Task 외부_모델_변경이_화면에_반영된다()
    {
        var cut = Render<ProbeComponent>();

        var model = cut.Instance.Model;

        await Task.Run(() => model.Value = 5);

        cut.WaitForAssertion(() => Assert.Equal("5", cut.Find("output").TextContent));
    }

    [Fact]
    public void 버튼_클릭은_명령을_실행해_화면을_갱신한다()
    {
        var cut = Render<ProbeComponent>();

        cut.Find("button").Click();

        Assert.Equal(3, cut.Instance.Model.Value);
        Assert.Equal("3", cut.Find("output").TextContent);
    }

    [Fact]
    public void 실행할_수_없는_명령은_버튼을_눌러도_실행되지_않는다()
    {
        var cut = Render<ProbeComponent>();
        cut.Instance.Model.AllowCommand = false;

        cut.Find("button").Click();

        Assert.Equal(1, cut.Instance.Model.Value);
        Assert.Equal("1", cut.Find("output").TextContent);
    }

    [Fact]
    public async Task 명령_예외가_발생한_뒤에도_외부_변경이_화면에_반영된다()
    {
        var cut = Render<ProbeComponent>();
        var component = cut.Instance;
        var command = new RelayCommand(() =>
        {
            component.Model.Value = 2;
            throw new InvalidOperationException("테스트 예외");
        });

        await cut.InvokeAsync(() =>
        {
            var error = Assert.Throws<InvalidOperationException>(() => component.Run(command));
            Assert.Equal("테스트 예외", error.Message);
            component.Model.Value = 8;
        });

        Assert.Equal("8", cut.Find("output").TextContent);
    }

    [Fact]
    public async Task 명령_실행_중_변경만_렌더링을_억제하고_이후_외부_변경은_반영한다()
    {
        var cut = Render<ProbeComponent>();
        var component = cut.Instance;
        var rendered = cut.RenderCount;

        // Call on the renderer dispatcher without a DOM event or a render in flight.
        // This isolates the component's suppression from the render queued by Blazor events.
        await cut.InvokeAsync(() => component.Run(component.Model.Increment));
        Assert.Equal(3, component.Model.Value);
        Assert.Equal(rendered, cut.RenderCount);
        Assert.Equal("1", cut.Find("output").TextContent);

        await cut.InvokeAsync(() => component.Model.Value = 4);

        Assert.Equal("4", cut.Find("output").TextContent);
    }

    [Fact]
    public void 각_컴포넌트는_독립적인_뷰모델을_사용한다()
    {
        var first = Render<ProbeComponent>();
        var second = Render<ProbeComponent>();

        first.Find("button").Click();

        Assert.NotSame(first.Instance.Model, second.Instance.Model);
        Assert.Equal("3", first.Find("output").TextContent);
        Assert.Equal("1", second.Find("output").TextContent);
    }

    [Fact]
    public async Task 컴포넌트가_제거되면_구독을_해제하고_후속_변경을_렌더링하지_않는다()
    {
        var cut = Render<ProbeComponent>();
        var component = cut.Instance;
        var model = component.Model;
        var rendered = cut.RenderCount;
        Assert.Equal(1, model.SubscriberCount);

        await DisposeComponentsAsync();
        model.Value = 9;

        Assert.Equal(0, model.SubscriberCount);
        Assert.Equal(1, component.Disposals);
        Assert.Equal(rendered, cut.RenderCount);
    }

    public sealed class ProbeComponent : ViewModelComponentBase<ProbeViewModel>
    {
        public ProbeViewModel Model => ViewModel;
        public int Initializations { get; private set; }
        public int SubscribersAtInitialization { get; private set; }
        public int Disposals { get; private set; }

        protected override void OnViewModelInitialized()
        {
            Initializations++;
            SubscribersAtInitialization = Model.SubscriberCount;
            Model.Value = 1;
        }

        public void Run(ICommand command) => ExecuteCommand(command);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "output");
            builder.AddContent(1, Model.Value);
            builder.CloseElement();
            builder.OpenElement(2, "button");
            builder.AddAttribute(3, "onclick",
                EventCallback.Factory.Create(this, () => Run(Model.Increment)));
            builder.AddContent(4, "증가");
            builder.CloseElement();
        }

        protected override void DisposeCore() => Disposals++;
    }

    public sealed class ProbeViewModel : INotifyPropertyChanged
    {
        private int value;

        public ProbeViewModel() => Increment = new RelayCommand(() =>
        {
            Value++;
            Value++;
        }, () => AllowCommand);

        public event PropertyChangedEventHandler? PropertyChanged;
        public int SubscriberCount => PropertyChanged?.GetInvocationList().Length ?? 0;
        public RelayCommand Increment { get; }
        public bool AllowCommand { get; set; } = true;

        public int Value
        {
            get => value;
            set
            {
                this.value = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }
    }
}
