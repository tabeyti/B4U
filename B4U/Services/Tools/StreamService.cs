using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Tools;

/// <inheritdoc />
public sealed class StreamService : IStreamService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;

    public StreamService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StreamRecord>> GetStreamsAsync(
        StreamQuery query,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _perforceService.StreamsAsync(query, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load streams for PathSpec={PathSpec} Filter={Filter}", query.PathSpec, query.Filter);
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<StreamSpecRecord?> GetStreamSpecAsync(
        string stream,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _perforceService.GetStreamSpecAsync(stream, change: null, includeInherited: false, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load stream spec {Stream}", stream);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<SpecSaveResult> SaveStreamSpecAsync(
        StreamSpecRecord spec,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _perforceService.SaveStreamSpecAsync(spec, force, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save stream spec {Stream}", spec.Stream);
            return new SpecSaveResult
            {
                Success = false,
                Message = ex.Message
            };
        }
    }

    /// <inheritdoc />
    public async Task<StreamCommandResult> CheckOutCurrentStreamSpecAsync(
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _perforceService.CheckOutCurrentStreamSpecAsync(changeId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to check out current stream spec");
            return new StreamCommandResult
            {
                Success = false,
                Message = ex.Message
            };
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OpenedStreamSpecRecord>> GetOpenedStreamSpecsAsync(
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _perforceService.OpenedStreamSpecsAsync(changeId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to query opened stream specs");
            return [];
        }
    }
}
