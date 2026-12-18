
using AutoMapper;
using Customer.API.Controllers;
using Customer.Application.Contracts.Persistence;
using Customer.Application.Features.Customers.Commands.CreateCustomer;
using Customer.Application.Features.Customers.Queries.GetCustomer;
using Customer.Application.Mappings;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Customer.Tests;

public class CustomerUnitTests
{
    private readonly CreateCustomerValidator _validator = new();

    [Fact]
    public void Validate_ValidCustomer_ReturnsValid()
    {
        var command = new CreateCustomerCommand
        {
            Email = "test@example.com",
            FirstName = "Hafsa",
            LastName = "Ayesha"
        };

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyEmail_ReturnsInvalid()
    {
        var command = new CreateCustomerCommand
        {
            Email = "",
            FirstName = "Hafsa",
            LastName = "Ayesha"
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Email");
    }

    [Fact]
    public void Validate_InvalidEmail_ReturnsInvalid()
    {
        var command = new CreateCustomerCommand
        {
            Email = "invalid-email",
            FirstName = "Hafsa",
            LastName = "Ayesha"
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyFirstName_ReturnsInvalid()
    {
        var command = new CreateCustomerCommand
        {
            Email = "test@example.com",
            FirstName = "",
            LastName = "Ayesha"
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "FirstName");
    }

    [Fact]
    public void Validate_EmptyLastName_ReturnsInvalid()
    {
        var command = new CreateCustomerCommand
        {
            Email = "test@example.com",
            FirstName = "Hafsa",
            LastName = ""
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "LastName");
    }

    [Fact]
    public void Validate_FieldMaximumLengths_Accepted()
    {
        var command = new CreateCustomerCommand
        {
            Email = new string('a', 243) + "@example.com",
            FirstName = new string('F', 128),
            LastName = new string('L', 128)
        };

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_FieldOverMaximumLengths_ReturnsInvalid()
    {
        var command = new CreateCustomerCommand
        {
            Email = new string('a', 250) + "@example.com",
            FirstName = new string('F', 129),
            LastName = new string('L', 129)
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Email");
        Assert.Contains(result.Errors, e => e.PropertyName == "FirstName");
        Assert.Contains(result.Errors, e => e.PropertyName == "LastName");
    }

    [Fact]
    public async Task CreateCustomer_ValidCommand_ReturnsCustomerDto()
    {
        var repository = new Mock<ICustomerRepository>();

        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        repository
            .Setup(r => r.AddAsync(It.IsAny<Customer.Domain.Entities.Customer>()))
            .ReturnsAsync((Customer.Domain.Entities.Customer customer) => customer);

        var handler = new CreateCustomerHandler(
            repository.Object,
            mapper,
            NullLogger<CreateCustomerHandler>.Instance);

        var command = new CreateCustomerCommand
        {
            Email = "test@example.com",
            FirstName = "Hafsa",
            LastName = "Ayesha"
        };

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(command.Email, result.Email);
        Assert.Equal(command.FirstName, result.FirstName);
        Assert.Equal(command.LastName, result.LastName);

        repository.Verify(
            r => r.AddAsync(It.IsAny<Customer.Domain.Entities.Customer>()),
            Times.Once);
    }

    [Fact]
    public async Task GetCustomer_ExistingCustomer_ReturnsMappedDto()
    {
        var customerId = Guid.NewGuid();
        var customer = new Customer.Domain.Entities.Customer(
            customerId,
            "test@example.com",
            "Hafsa",
            "Ayesha");
        var repository = new Mock<ICustomerRepository>();
        repository.Setup(r => r.GetByIdAsync(customerId))
            .ReturnsAsync(customer);

        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        var handler = new CustomerQueryHandler(repository.Object, mapper);
        var result = await handler.Handle(
            new CustomerQuery(customerId),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(customer.Email, result.Email);
        Assert.Equal(customer.FirstName, result.FirstName);
        Assert.Equal(customer.LastName, result.LastName);
    }

    [Fact]
    public async Task GetCustomer_UnknownCustomer_ReturnsNull()
    {
        var repository = new Mock<ICustomerRepository>();
        repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Customer.Domain.Entities.Customer)null!);

        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>()).CreateMapper();

        var handler = new CustomerQueryHandler(repository.Object, mapper);
        var result = await handler.Handle(
            new CustomerQuery(Guid.NewGuid()),
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetCustomerById_ExistingCustomer_ReturnsOkWithCustomer()
    {
        var customerId = Guid.NewGuid();
        var customer = new CustomerDto
        {
            Email = "test@example.com",
            FirstName = "Hafsa",
            LastName = "Ayesha"
        };
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(
                It.Is<CustomerQuery>(q => q.Id == customerId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(customer);

        var result = await new CustomersController(mediator.Object)
            .GetCustomerById(customerId);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(customer, ok.Value);
    }

    [Fact]
    public async Task GetCustomerById_UnknownCustomer_ReturnsNotFound()
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(
                It.IsAny<CustomerQuery>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CustomerDto)null!);

        var result = await new CustomersController(mediator.Object)
            .GetCustomerById(Guid.NewGuid());

        Assert.IsType<NotFoundResult>(result);
    }
}
