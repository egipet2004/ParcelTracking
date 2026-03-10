using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.Services;
using Asp.Versioning;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Addresses")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addressService;
    private readonly ILogger<AddressesController> _logger;

    public AddressesController(
        IAddressService addressService,
        ILogger<AddressesController> logger)
    {
        _addressService = addressService;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves a paginated list of addresses.
    /// </summary>
    /// <param name="page">The page number to return. The default value is 1.</param>
    /// <param name="pageSize">The number of addresses to return per page. The default value is 50.</param>
    /// <returns>A paginated collection of registered addresses.</returns>
    /// <response code="200">The addresses were retrieved successfully.</response>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AddressDto>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var result = await _addressService.GetAllAsync(page, pageSize);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a single address by its unique identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the address.</param>
    /// <returns>The requested address.</returns>
    /// <response code="200">The address was found and returned successfully.</response>
    /// <response code="400">The supplied address identifier is not a valid GUID.</response>
    /// <response code="404">No address with the specified identifier was found.</response>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AddressDto>> GetById(int id)
    {
        var address = await _addressService.GetByIdAsync(id);

        if (address is null)
            return NotFound();

        return Ok(address);
    }

    /// <summary>
    /// Creates a new address record.
    /// </summary>
    /// <param name="request">The address details to create.</param>
    /// <returns>The newly created address.</returns>
    /// <response code="201">The address was created successfully.</response>
    /// <response code="400">The request payload is invalid.</response>
    [HttpPost]
    public async Task<ActionResult<AddressDto>> Create(CreateAddressRequest request)
    {
        var address = await _addressService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = address.Id }, address);
    }

    /// <summary>
    /// Replaces an existing address with the provided values.
    /// </summary>
    /// <param name="id">The unique identifier of the address to update.</param>
    /// <param name="request">The full set of address values to persist.</param>
    /// <returns>The updated address.</returns>
    /// <response code="200">The address was updated successfully.</response>
    /// <response code="400">The request body failed validation or the supplied identifier is not a valid GUID.</response>
    /// <response code="404">No address with the specified identifier was found.</response>    
    [HttpPut("{id}")]
    public async Task<ActionResult<AddressDto>> Update(int id, UpdateAddressRequest request)
    {
        var address = await _addressService.UpdateAsync(id, request);

        if (address is null)
            return NotFound();

        return Ok(address);
    }

    /// <summary>
    /// Deletes an address if it is not referenced by any parcels.
    /// </summary>
    /// <param name="id">The unique identifier of the address to delete.</param>
    /// <returns>No content when the address is deleted successfully.</returns>
    /// <response code="204">The address was deleted successfully.</response>
    /// <response code="400">The supplied address identifier is not a valid GUID.</response>
    /// <response code="404">No address with the specified identifier was found.</response>
    /// <response code="409">The address cannot be deleted because it is referenced by existing parcels.</response>    
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var deleted = await _addressService.DeleteAsync(id);

            if (!deleted)
                return NotFound();

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}