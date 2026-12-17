
using Account.Application.Contracts.Persistence;
using Account.Application.Exceptions;
using Account.Application.Features.Accounts.Commands.Adding;
using Account.Application.Features.Accounts.Commands.CreateAccount;
using Account.Application.Features.Accounts.Commands.Withdrawing;
using Account.Application.Features.Accounts.Queries.GetAccount;
using Account.Application.Mappings;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Account.Tests;

public class AccountUnitTests
{
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _accountId = Guid.NewGuid();

    [Fact]
    public void CreateAccountValidator_EmptyCustomerId_ReturnsInvalid()
    {
        var validator = new CreateAccountValidator();
        var result = validator.Validate(new CreateAccountCommand
        {
            CustomerId = Guid.Empty
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateAccountValidator_ValidCustomerId_ReturnsValid()
    {
        var validator = new CreateAccountValidator();
        var result = validator.Validate(new CreateAccountCommand
        {
            CustomerId = _customerId
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AddingValidator_ZeroAmount_ReturnsInvalid()
    {
        var validator = new AddingValidator();
        var result = validator.Validate(new AddingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = 0
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AddingValidator_ValidAmount_ReturnsValid()
    {
        var validator = new AddingValidator();
        var result = validator.Validate(new AddingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = 100
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void WithdrawingValidator_NegativeAmount_ReturnsInvalid()
    {
        var validator = new WithdrawingValidator();
        var result = validator.Validate(new WithdrawingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = -50
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void WithdrawingValidator_ValidAmount_ReturnsValid()
    {
        var validator = new WithdrawingValidator();
        var result = validator.Validate(new WithdrawingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = 50
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task CreateAccount_ValidCommand_ReturnsNewAccountId()
    {
        var repository = new Mock<IAccountRepository>();
        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        var newId = Guid.NewGuid();

        repository
            .Setup(r => r.AddAsync(It.IsAny<Account.Domain.Entities.Account>()))
            .ReturnsAsync((Account.Domain.Entities.Account account) =>
            {
                return new Account.Domain.Entities.Account(
                    newId,
                    account.CustomerId,
                    account.Balance);
            });

        var handler = new CreateAccountHandler(
            repository.Object,
            mapper,
            NullLogger<CreateAccountHandler>.Instance);

        var result = await handler.Handle(
            new CreateAccountCommand { CustomerId = _customerId },
            CancellationToken.None);

        Assert.Equal(newId, result);
        repository.Verify(
            r => r.AddAsync(It.IsAny<Account.Domain.Entities.Account>()),
            Times.Once);
    }

    [Fact]
    public async Task AddingHandler_ValidDeposit_IncreasesBalance()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, _customerId, 500);

        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync(account);
        repository.Setup(r => r.UpdateAsync(account))
            .Returns(Task.CompletedTask);

        var handler = new AddingHandler(
            repository.Object,
            NullLogger<AddingHandler>.Instance);

        await handler.Handle(new AddingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = 200
        }, CancellationToken.None);

        Assert.Equal(700, account.Balance);
        repository.Verify(r => r.UpdateAsync(account), Times.Once);
    }

    [Fact]
    public async Task AddingHandler_AccountDoesNotExist_ThrowsNotFoundException()
    {
        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync((Account.Domain.Entities.Account?)null);

        var handler = new AddingHandler(
            repository.Object,
            NullLogger<AddingHandler>.Instance);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new AddingCommand
            {
                CustomerId = _customerId,
                AccountId = _accountId,
                Amount = 100
            }, CancellationToken.None));
    }

    [Fact]
    public async Task AddingHandler_WrongCustomer_ThrowsUnauthorizedAccessException()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, Guid.NewGuid(), 500);

        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync(account);

        var handler = new AddingHandler(
            repository.Object,
            NullLogger<AddingHandler>.Instance);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new AddingCommand
            {
                CustomerId = _customerId,
                AccountId = _accountId,
                Amount = 100
            }, CancellationToken.None));
    }

    [Fact]
    public async Task WithdrawingHandler_ValidWithdrawal_DecreasesBalance()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, _customerId, 500);

        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync(account);
        repository.Setup(r => r.UpdateAsync(account))
            .Returns(Task.CompletedTask);

        var handler = new WithdrawingHandler(
            repository.Object,
            NullLogger<WithdrawingHandler>.Instance);

        await handler.Handle(new WithdrawingCommand
        {
            CustomerId = _customerId,
            AccountId = _accountId,
            Amount = 200
        }, CancellationToken.None);

        Assert.Equal(300, account.Balance);
        repository.Verify(r => r.UpdateAsync(account), Times.Once);
    }

    [Fact]
    public async Task WithdrawingHandler_InsufficientBalance_ThrowsException()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, _customerId, 100);

        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync(account);

        var handler = new WithdrawingHandler(
            repository.Object,
            NullLogger<WithdrawingHandler>.Instance);

        await Assert.ThrowsAsync<InsufficientBalanceException>(() =>
            handler.Handle(new WithdrawingCommand
            {
                CustomerId = _customerId,
                AccountId = _accountId,
                Amount = 200
            }, CancellationToken.None));

        Assert.Equal(100, account.Balance);
    }

    [Fact]
    public async Task WithdrawingHandler_WrongCustomer_ThrowsUnauthorizedAccessException()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, Guid.NewGuid(), 500);

        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync(account);

        var handler = new WithdrawingHandler(
            repository.Object,
            NullLogger<WithdrawingHandler>.Instance);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.Handle(new WithdrawingCommand
            {
                CustomerId = _customerId,
                AccountId = _accountId,
                Amount = 100
            }, CancellationToken.None));
    }

    [Fact]
    public async Task WithdrawingHandler_AccountDoesNotExist_ThrowsNotFoundException()
    {
        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetByIdAsync(_accountId))
            .ReturnsAsync((Account.Domain.Entities.Account?)null);

        var handler = new WithdrawingHandler(
            repository.Object,
            NullLogger<WithdrawingHandler>.Instance);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new WithdrawingCommand
            {
                CustomerId = _customerId,
                AccountId = _accountId,
                Amount = 100
            }, CancellationToken.None));
    }

    [Fact]
    public void GetAccountValidator_EmptyIds_ReturnsInvalid()
    {
        var validator = new GetAccountValidator();
        var result = validator.Validate(new AccountQuery
        {
            AccountId = Guid.Empty,
            CustomerId = Guid.Empty
        });

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public async Task GetAccountHandler_ValidIds_ReturnsMappedAccount()
    {
        var account = new Account.Domain.Entities.Account(
            _accountId, _customerId, 500);
        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Account.Domain.Entities.Account, bool>>>()))
            .ReturnsAsync(account);

        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        var handler = new AccountQueryHandler(
            repository.Object,
            mapper,
            NullLogger<AccountQueryHandler>.Instance);

        var result = await handler.Handle(new AccountQuery
        {
            AccountId = _accountId,
            CustomerId = _customerId
        }, CancellationToken.None);

        Assert.Equal(_accountId, result.AccountId);
        Assert.Equal(_customerId, result.CustomerId);
        Assert.Equal(500, result.Balance);
    }

    [Fact]
    public async Task GetAccountHandler_AccountDoesNotExist_ThrowsNotFoundException()
    {
        var repository = new Mock<IAccountRepository>();
        repository.Setup(r => r.GetAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Account.Domain.Entities.Account, bool>>>()))
            .ReturnsAsync((Account.Domain.Entities.Account?)null);

        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        var handler = new AccountQueryHandler(
            repository.Object,
            mapper,
            NullLogger<AccountQueryHandler>.Instance);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new AccountQuery
            {
                AccountId = _accountId,
                CustomerId = _customerId
            }, CancellationToken.None));
    }
}
