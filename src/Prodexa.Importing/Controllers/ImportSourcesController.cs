using Microsoft.AspNetCore.Mvc;
using Prodexa.Core.Importing;
using Prodexa.Importing.Models;
using Prodexa.Importing.Services;

namespace Prodexa.Importing.Controllers;

/// <summary>
/// Exposes source registration and CSV import execution history.
/// </summary>
[ApiController]
[Route("api/import/sources")]
public sealed class ImportSourcesController(ImportWorkspaceService workspace) : ControllerBase
{
    /// <summary>
    /// Lists registered and previously used source namespaces.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ImportSourceInfo>>> List(CancellationToken cancellationToken)
    {
        return Ok(await workspace.ListSourcesAsync(cancellationToken));
    }

    /// <summary>
    /// Registers a source explicitly.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ImportSourceInfo>> Register(ImportSourceInfo source, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await workspace.RegisterAsync(source, cancellationToken));
        }
        catch (ImportValidationException exception)
        {
            return BadRequest(exception.Message);
        }
        catch (ImportConflictException exception)
        {
            return Conflict(exception.Message);
        }
    }

    /// <summary>
    /// Lists CSV execution attempts belonging to one source.
    /// </summary>
    [HttpGet("history")]
    public async Task<ActionResult<List<CsvImportRun>>> History([FromQuery] string sourceSystem, [FromQuery] int offset = 0, [FromQuery] int limit = 50, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || sourceSystem.Length > 100 || offset < 0 || limit is < 1 or > 100)
            return BadRequest("Specify a source, nonnegative offset and limit from 1 to 100.");

        return Ok(await workspace.GetHistoryAsync(sourceSystem, offset, limit, cancellationToken));
    }
}
