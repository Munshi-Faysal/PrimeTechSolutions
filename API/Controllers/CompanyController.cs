using Application.Interface;
using Microsoft.AspNetCore.Mvc;
using Shared.DTO;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public sealed class CompanyController : ControllerBase
    {
        private readonly ICompany _companyService;
        private readonly ILogger<CompanyController> _logger;

        public CompanyController(
            ICompany companyService,
            ILogger<CompanyController> logger)
        {
            _companyService = companyService;
            _logger = logger;
        }

        [HttpGet("GetAllCompany")]
        public async Task<IActionResult> GetAllCompany(
            CancellationToken cancellationToken)
        {
            try
            {
                var companyId = int.Parse(User.FindFirstValue("company_id")!);
                var company = await _companyService.GetCompanyByIdAsync(companyId, cancellationToken);
                var result = company is null ? Array.Empty<CompanyDTO>() : new[] { company };

                return Ok(new
                {
                    Status = StatusCodes.Status200OK,
                    Message = "Companies retrieved successfully.",
                    Data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred while retrieving companies.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        Status = StatusCodes
                            .Status500InternalServerError,

                        Message = "An error occurred while retrieving companies."
                    });
            }
        }

        [HttpGet("GetCompanyById/{id:int}")]
        public async Task<IActionResult> GetCompanyById(
            [FromRoute] int id,
            CancellationToken cancellationToken)
        {
            try
            {
                var companyId = int.Parse(User.FindFirstValue("company_id")!);
                if (id != companyId) return Forbid();
                var result = await _companyService
                    .GetCompanyByIdAsync(
                        id,
                        cancellationToken);

                if (result is null)
                {
                    return NotFound(new
                    {
                        Status = StatusCodes.Status404NotFound,
                        Message = $"Company with ID {id} was not found."
                    });
                }

                return Ok(new
                {
                    Status = StatusCodes.Status200OK,
                    Message = "Company retrieved successfully.",
                    Data = result
                });
            }
            catch (ValidationException ex)
            {
                return BadRequest(new
                {
                    Status = StatusCodes.Status400BadRequest,
                    Message = ex.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred while retrieving company {CompanyId}.",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        Status = StatusCodes
                            .Status500InternalServerError,

                        Message = "An error occurred while retrieving the company."
                    });
            }
        }

        [HttpPost("CreateOrUpdateCompany")]
        public async Task<IActionResult> CreateOrUpdateCompany(
            [FromBody] CreateOrUpdateCompanyRequest request,
            CancellationToken cancellationToken)
        {
#pragma warning disable CS0162
            return StatusCode(StatusCodes.Status405MethodNotAllowed, new
            {
                Status = StatusCodes.Status405MethodNotAllowed,
                Message = "Company administration is disabled for tenant accounts. Use invoice field setup instead."
            });
            try
            {
                var companyId = int.Parse(User.FindFirstValue("company_id")!);
                if (request.Id != companyId) return Forbid();
                var isNewCompany = request.Id == 0;

                var result = await _companyService
                    .CreateOrUpdateCompanyAsync(
                        request,
                        cancellationToken);

                return Ok(new
                {
                    Status = StatusCodes.Status200OK,

                    Message = isNewCompany
                        ? "Company created successfully."
                        : "Company updated successfully.",

                    Data = result
                });
            }
            catch (ValidationException ex)
            {
                return BadRequest(new
                {
                    Status = StatusCodes.Status400BadRequest,
                    Message = ex.Message
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new
                {
                    Status = StatusCodes.Status404NotFound,
                    Message = ex.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred while creating or updating a company.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        Status = StatusCodes
                            .Status500InternalServerError,

                        Message = "An error occurred while saving the company."
                    });
            }
        }

        [HttpDelete("DeleteCompany/{id:int}")]
        public async Task<IActionResult> DeleteCompany(
            [FromRoute] int id,
            CancellationToken cancellationToken)
        {
            try
            {
                return StatusCode(StatusCodes.Status405MethodNotAllowed, new
                {
                    Status = StatusCodes.Status405MethodNotAllowed,
                    Message = "Seeded companies cannot be deleted from a tenant account."
                });
#pragma warning disable CS0162
                var deleted = await _companyService
                    .DeleteCompanyAsync(
                        id,
                        cancellationToken);

                if (!deleted)
                {
                    return NotFound(new
                    {
                        Status = StatusCodes.Status404NotFound,
                        Message = $"Company with ID {id} was not found."
                    });
                }

                return Ok(new
                {
                    Status = StatusCodes.Status200OK,
                    Message = "Company deleted successfully."
                });
            }
            catch (ValidationException ex)
            {
                return BadRequest(new
                {
                    Status = StatusCodes.Status400BadRequest,
                    Message = ex.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred while deleting company {CompanyId}.",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        Status = StatusCodes
                            .Status500InternalServerError,

                        Message = "An error occurred while deleting the company."
                    });
                }
#pragma warning restore CS0162
                }
            }
#pragma warning restore CS0162
        }
