using System.Data.Common;
using ChowkBeram.Template.Persistence.Contexts;
using ChowkBeram.Template.Persistence.Entities;
using ChowkBeram.Template.Service.DTOs;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using Xunit.Sdk;

namespace ChowkBeram.Template.UnitTests
{
    public sealed class ContractValidatorTests
    {
        private static readonly ContractValidator Validator = new(typeof(ItemDto).Assembly);
        private static readonly ContractValidator Fixtures = new(typeof(ContractValidatorTests).Assembly);

        [Fact]
        public void PositionalRecordsIncludeValidatedOutParameters()
        {
            Validator.CheckContract(typeof(ItemDto));
            Validator.CheckContract(typeof(CreateItemDto));
            var parameters = typeof(ItemDto).GetMethod("Deconstruct")!.GetParameters();
            Assert.Equal(new[] { typeof(Guid).MakeByRefType(), typeof(string).MakeByRefType(),
                typeof(DateTimeOffset).MakeByRefType() }, parameters.Select(p => p.ParameterType));
            foreach (var parameter in parameters)
            {
                Assert.True(parameter.IsOut);
                Validator.CheckContract(parameter.ParameterType);
            }
        }

        [Fact]
        public void NestedRecordsArraysAndCollectionsAreAllowed()
        {
            Validator.CheckContract(typeof(Task<IReadOnlyList<ItemDto[]>>));
            Fixtures.CheckContract(typeof(DTOs.EnvelopeDto));
        }

        [Fact]
        public void PersistenceEntitiesCannotHideBehindWrappers()
        {
            var entity = typeof(ItemEntity);
            Reject(entity, entity, "External type");
            Reject(entity.MakeByRefType(), entity, "by-ref element");
            Reject(entity.MakeArrayType(), entity, "array element");
            Reject(typeof(List<ItemEntity>), entity, "List`1 argument");
            Reject(typeof(Task<IReadOnlyList<ItemEntity[]>>), entity, "array element");
        }

        [Fact]
        public void UnsupportedTypesAreRejectedForTheCorrectReason()
        {
            foreach (var type in new[] { typeof(IQueryable), typeof(IQueryable<ItemDto>), typeof(DbSet<ItemEntity>) })
                Reject(type, type, "IQueryable is forbidden");
            foreach (var type in new[] { typeof(DbContext), typeof(ServiceDbContext), typeof(NpgsqlConnection),
                typeof(DbConnection), typeof(DbTransaction), typeof(Uri), typeof(object) })
                Reject(type, type, "External type");
            foreach (var type in new[] { typeof(int).MakePointerType(), typeof(Span<byte>), typeof(List<>) })
                Reject(type, type, "unsupported");
            Reject(typeof(Dictionary<string, ItemDto>), typeof(Dictionary<string, ItemDto>), "Unapproved generic");
        }

        [Fact]
        public void FailuresIdentifyDeclaringMembersAndNestedPath()
        {
            var error = Assert.Throws<XunitException>(() => Fixtures.CheckContract(typeof(Interfaces.IDerivedService)));
            foreach (var part in new[] { "IDerivedService", "inherited", "IParentService.Read return",
                "OuterDto property Payload", "array element", "InnerDto property Connection",
                typeof(DbConnection).FullName!, typeof(DbConnection).Assembly.FullName! })
                Assert.Contains(part, error.Message);
            CheckMember(typeof(DTOs.FieldDto), "field Value");
            CheckMember(typeof(DTOs.ConstructorDto), "constructor parameter value");
            CheckMember(typeof(Interfaces.IOutputService), "Read parameter value -> by-ref element");
            CheckMember(typeof(Interfaces.IParameterService), "Write parameter value");
        }

        private static void CheckMember(Type type, string member)
        {
            var error = Assert.Throws<XunitException>(() => Fixtures.CheckContract(type));
            Assert.Contains(member, error.Message);
            Assert.Contains(typeof(Uri).FullName!, error.Message);
        }

        private static void Reject(Type input, Type offending, string reason)
        {
            var error = Assert.Throws<XunitException>(() => Validator.CheckContract(input));
            Assert.Contains(offending.FullName!, error.Message);
            Assert.Contains(offending.Assembly.FullName!, error.Message);
            Assert.Contains(typeof(ItemDto).Assembly.GetName().Name!, error.Message);
            Assert.Contains(reason, error.Message);
        }
    }
}

// Test-only contract shapes; never exported by Service.
namespace ChowkBeram.Template.UnitTests.DTOs
{
    internal sealed record LeafDto(Guid Id);
    internal sealed record EnvelopeDto(LeafDto Child, IReadOnlyList<LeafDto[]> Entries);
    internal sealed record OuterDto(IReadOnlyList<InnerDto[]> Payload);
    internal sealed record InnerDto(DbConnection Connection);
    internal sealed class FieldDto { public readonly Uri Value = new("https://example.invalid"); }
    internal sealed class ConstructorDto { public ConstructorDto(Uri value) => ArgumentNullException.ThrowIfNull(value); }
}

namespace ChowkBeram.Template.UnitTests.Interfaces
{
    internal interface IParentService { DTOs.OuterDto Read(); }
    internal interface IDerivedService : IParentService { }
    internal interface IOutputService { void Read(out Uri value); }
    internal interface IParameterService { void Write(Uri value); }
}
