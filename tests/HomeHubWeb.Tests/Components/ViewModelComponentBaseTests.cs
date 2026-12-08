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
    public async Task 컴포넌트가_제거되면_변경_이벤트_구독을_해제한다()
    {
        var cut = Render<ProbeComponent>();
        var component = cut.Instance;
        var model = component.Model;
        Assert.Equal(1, model.SubscriberCount);

        await DisposeComponentsAsync();

        Assert.Equal(0, model.SubscriberCount);
    }

    public sealed class ProbeComponent : ViewModelComponentBase<ProbeViewModel>
    {
        public ProbeViewModel Model => ViewModel;
        protected override void OnViewModelInitialized() => Model.Value = 1;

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
