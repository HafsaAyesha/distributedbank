
using Account.Application.Contracts.Persistence;
using Account.Application.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Account.Application.Features.Accounts.Commands.Withdrawing
{
    public class WithdrawingHandler : IRequestHandler<WithdrawingCommand>
    {
        private readonly IAccountRepository _accountRepository;
        private readonly ILogger<WithdrawingHandler> _logger;

        public WithdrawingHandler(
            IAccountRepository accountRepository,
            ILogger<WithdrawingHandler> logger)
        {
            _accountRepository = accountRepository;
            _logger = logger;
        }

        public async Task Handle(
            WithdrawingCommand request,
            CancellationToken cancellationToken)
        {
            var accountUpdate = await _accountRepository.GetByIdAsync(request.AccountId);

            if (accountUpdate is null)
                throw new NotFoundException(
                    nameof(Domain.Entities.Account), request.AccountId);

            if (accountUpdate.CustomerId != request.CustomerId)
                throw new UnauthorizedAccessException();

            if (accountUpdate.Balance < request.Amount)
                throw new InsufficientBalanceException(accountUpdate.Balance);

            accountUpdate.Balance -= request.Amount;

            await _accountRepository.UpdateAsync(accountUpdate);
        }
    }
}
