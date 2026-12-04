using Relay.Dispatcher.Contracts.Commands;
using Relay.Dispatcher.Contracts.Handlers;
using Relay.Dispatcher.Contracts.Pipelines;
using Relay.Validation;

namespace Relay.Benchmarks.RelayScenario;

public sealed record RelayCommand(int Value) : ICommand<int>;

public sealed class RelayCommandHandler : ICommandHandler<RelayCommand, int>
{
    public Task<int> InvokeAsync(RelayCommand command, CancellationToken cancellationToken)
        => Task.FromResult(command.Value);
}

public sealed class RelayCommandValidator : IValidator<RelayCommand>
{
    public Task<ValidationResult> ValidateAsync(RelayCommand command, CancellationToken cancellationToken)
        => Task.FromResult(command.Value < 0
            ? ValidationResult.NotNull(nameof(RelayCommand.Value))
            : ValidationResult.Success());
}

public abstract class RelayPassThroughBehavior : IPipelineBehavior<RelayCommand, int>
{
    public abstract int Order { get; }

    public Task<int> Handle(RelayCommand request, Func<CancellationToken, Task<int>> next, IHandler handler, CancellationToken cancellationToken)
        => next(cancellationToken);
}

public sealed class RelayFirstBehavior : RelayPassThroughBehavior
{
    public override int Order => 1;
}

public sealed class RelaySecondBehavior : RelayPassThroughBehavior
{
    public override int Order => 2;
}
