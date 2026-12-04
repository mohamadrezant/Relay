using MediatR;

namespace Relay.Benchmarks.MediatRScenario;

public sealed record MediatRCommand(int Value) : IRequest<int>;

public sealed class MediatRCommandHandler : IRequestHandler<MediatRCommand, int>
{
    public Task<int> Handle(MediatRCommand request, CancellationToken cancellationToken)
        => Task.FromResult(request.Value);
}

public abstract class MediatRPassThroughBehavior : IPipelineBehavior<MediatRCommand, int>
{
    public Task<int> Handle(MediatRCommand request, RequestHandlerDelegate<int> next, CancellationToken cancellationToken)
        => next();
}

public sealed class MediatRFirstBehavior : MediatRPassThroughBehavior;

public sealed class MediatRSecondBehavior : MediatRPassThroughBehavior;
