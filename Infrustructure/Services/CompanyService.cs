using Application.Interface;
using Dapper;
using Domain;
using Microsoft.Data.SqlClient;
using Shared.DTO;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;

namespace Infrastructure.Services
{
    public sealed class CompanyService : ICompany
    {
        private readonly DapperContext _dapperContext;

        public CompanyService(DapperContext dapperContext)
        {
            _dapperContext = dapperContext;
        }

        public async Task<IReadOnlyList<CompanyDTO>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            using var connection = _dapperContext.CreateConnection();

            var command = new CommandDefinition(
                commandText: "dbo.usp_Company_GetAll",
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            using var multipleResult =
                await connection.QueryMultipleAsync(command);

            var companies = (
                await multipleResult.ReadAsync<CompanyRow>()
            ).ToList();

            var dynamicFields = (
                await multipleResult.ReadAsync<CompanyDynamicFieldRow>()
            ).ToList();

            var dynamicFieldsByCompany = dynamicFields
                .GroupBy(x => x.CompanyId)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .Select(MapDynamicField)
                        .ToList());

            var result = companies
                .Select(company => new CompanyDTO
                {
                    Id = company.Id,
                    Name = company.Name,
                    Address = company.Address,

                    DynamicFields =
                        dynamicFieldsByCompany.TryGetValue(
                            company.Id,
                            out var fields)
                            ? fields
                            : new List<CompanyDynamicFieldDTO>()
                })
                .ToList();

            return result;
        }

        public async Task<CompanyDTO?> GetCompanyByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                throw new ValidationException(
                    "Valid company ID is required.");
            }

            using var connection = _dapperContext.CreateConnection();

            var parameters = new DynamicParameters();
            parameters.Add(
                "@Id",
                id,
                DbType.Int32,
                ParameterDirection.Input);

            var command = new CommandDefinition(
                commandText: "dbo.usp_Company_GetById",
                parameters: parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            using var multipleResult =
                await connection.QueryMultipleAsync(command);

            var company =
                await multipleResult.ReadFirstOrDefaultAsync<CompanyRow>();

            if (company is null)
            {
                return null;
            }

            var dynamicFields = (
                await multipleResult.ReadAsync<CompanyDynamicFieldRow>()
            ).Select(MapDynamicField).ToList();

            return new CompanyDTO
            {
                Id = company.Id,
                Name = company.Name,
                Address = company.Address,
                DynamicFields = dynamicFields
            };
        }

        public async Task<CompanyDTO> CreateOrUpdateCompanyAsync(
            CreateOrUpdateCompanyRequest request,
            CancellationToken cancellationToken = default)
        {
            ValidateCompanyRequest(request);

            var dynamicFields = request.DynamicFields
                .Select(field => new
                {
                    FieldId = field.FieldId,

                    Label = field.Label.Trim(),

                    Value = string.IsNullOrWhiteSpace(field.Value)
                        ? null
                        : field.Value.Trim()
                })
                .ToList();

            var dynamicFieldsJson =
                JsonSerializer.Serialize(dynamicFields);

            using var connection = _dapperContext.CreateConnection();

            var parameters = new DynamicParameters();

            parameters.Add(
                "@Id",
                request.Id,
                DbType.Int32);

            parameters.Add(
                "@Name",
                request.Name.Trim(),
                DbType.String);

            parameters.Add(
                "@Address",
                string.IsNullOrWhiteSpace(request.Address)
                    ? null
                    : request.Address.Trim(),
                DbType.String);

            parameters.Add(
                "@DynamicFieldsJson",
                dynamicFieldsJson,
                DbType.String);

            var command = new CommandDefinition(
                commandText: "dbo.usp_Company_CreateOrUpdate",
                parameters: parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            int companyId;

            try
            {
                companyId =
                    await connection.QuerySingleAsync<int>(command);
            }
            catch (SqlException ex) when (ex.Number == 50001)
            {
                throw new ValidationException(ex.Message);
            }
            catch (SqlException ex) when (ex.Number == 50002)
            {
                throw new KeyNotFoundException(ex.Message);
            }

            var result = await GetCompanyByIdAsync(
                companyId,
                cancellationToken);

            return result
                ?? throw new InvalidOperationException(
                    "Company was saved, but the saved data could not be retrieved.");
        }

        public async Task<bool> DeleteCompanyAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                throw new ValidationException(
                    "Valid company ID is required.");
            }

            using var connection = _dapperContext.CreateConnection();

            var parameters = new DynamicParameters();
            parameters.Add(
                "@Id",
                id,
                DbType.Int32);

            var command = new CommandDefinition(
                commandText: "dbo.usp_Company_Delete",
                parameters: parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken);

            return await connection.QuerySingleAsync<bool>(command);
        }

        private static void ValidateCompanyRequest(
            CreateOrUpdateCompanyRequest request)
        {
            if (request is null)
            {
                throw new ValidationException(
                    "Company information is required.");
            }

            if (request.Id < 0)
            {
                throw new ValidationException(
                    "Company ID cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ValidationException(
                    "Company name is required.");
            }

            if (request.Name.Trim().Length > 200)
            {
                throw new ValidationException(
                    "Company name cannot exceed 200 characters.");
            }

            if (request.Address?.Trim().Length > 500)
            {
                throw new ValidationException(
                    "Company address cannot exceed 500 characters.");
            }

            if (request.DynamicFields is null)
            {
                request.DynamicFields =
                    new List<CompanyDynamicFieldRequest>();
            }

            if (request.DynamicFields.Any(x => x.FieldId < 0))
            {
                throw new ValidationException(
                    "Dynamic field ID cannot be negative.");
            }

            if (request.DynamicFields.Any(x =>
                    string.IsNullOrWhiteSpace(x.Label)))
            {
                throw new ValidationException(
                    "Every dynamic field must have a label.");
            }

            if (request.DynamicFields.Any(x =>
                    x.Label.Trim().Length > 150))
            {
                throw new ValidationException(
                    "Dynamic field label cannot exceed 150 characters.");
            }

            if (request.DynamicFields.Any(x =>
                    x.Value?.Trim().Length > 2000))
            {
                throw new ValidationException(
                    "Dynamic field value cannot exceed 2000 characters.");
            }

            var duplicateLabels = request.DynamicFields
                .GroupBy(
                    x => x.Label.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToList();

            if (duplicateLabels.Count > 0)
            {
                throw new ValidationException(
                    $"Duplicate dynamic field labels: " +
                    $"{string.Join(", ", duplicateLabels)}");
            }
        }

        private static CompanyDynamicFieldDTO MapDynamicField(
            CompanyDynamicFieldRow row)
        {
            return new CompanyDynamicFieldDTO
            {
                FieldId = row.FieldId,
                DisplayName = row.DisplayName,
                DataType = row.DataType,
                Value = row.Value
            };
        }

        
    }
}
