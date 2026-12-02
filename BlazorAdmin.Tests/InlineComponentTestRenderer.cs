using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlazorAdmin.Tests;

// Deze tests koppelen bestaande pagina-instanties zonder de Blazor-levenscyclus te starten.
// Alleen dit testharnas gebruikt daarvoor de RenderTree-API; HtmlRenderer rendert via SetParametersAsync.
#pragma warning disable BL0006
internal sealed class InlineComponentTestRenderer(bool negeerRenderfouten = false)
    : Renderer(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance)
{
    public override Dispatcher Dispatcher { get; } = new InlineDispatcher();

    public void Attach(IComponent component) => AssignRootComponentId(component);

    protected override void HandleException(Exception exception)
    {
        if (!negeerRenderfouten)
            ExceptionDispatchInfo.Capture(exception).Throw();
    }

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
}
#pragma warning restore BL0006

file sealed class InlineDispatcher : Dispatcher
{
    public override bool CheckAccess() => true;
    public override Task InvokeAsync(Action workItem)
    {
        workItem();
        return Task.CompletedTask;
    }

    public override Task InvokeAsync(Func<Task> workItem) => workItem();
    public override Task<TResult> InvokeAsync<TResult>(Func<TResult> workItem) => Task.FromResult(workItem());
    public override Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> workItem) => workItem();
}
