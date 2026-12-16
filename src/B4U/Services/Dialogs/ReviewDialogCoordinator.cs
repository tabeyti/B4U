using B4U.Perforce;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates Swarm review dialogs.
/// </summary>
public sealed class ReviewDialogCoordinator : IReviewDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly PerforceService _perforceService;
    private readonly ISwarmService _swarmService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IDialogHost _host;

    public ReviewDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        ISwarmService swarmService,
        IToolNavigationService toolNavigationService,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _swarmService = swarmService ?? throw new ArgumentNullException(nameof(swarmService));
        _toolNavigationService = toolNavigationService ?? throw new ArgumentNullException(nameof(toolNavigationService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(
        string changeId,
        string description,
        string workspace)
    {
        try
        {
            _logger.Debug("Showing create review dialog for changelist {ChangeId}", changeId);

            var viewModel = new CreateReviewDialogViewModel(
                _logger,
                _notificationService,
                _perforceService,
                _swarmService,
                _toolNavigationService);

            await viewModel.InitializeAsync(changeId, description, workspace);

            CreateReviewDialogResult? result = await _host.ShowDialogWithResultAsync<CreateReviewDialogView, CreateReviewDialogViewModel, CreateReviewDialogResult?>(
                viewModel,
                DialogOptionsFactory.CreateDialogOptions(canResize: true, canDragMove: true),
                _ => new CreateReviewDialogResult { IsConfirmed = true }).ConfigureAwait(false);
            if (result != null)
            {
                _logger.Debug("Create review dialog confirmed");
                return result;
            }

            _logger.Debug("Create review dialog cancelled");
            return null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing create review dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId)
    {
        try
        {
            _logger.Debug("Showing approve review dialog for review {ReviewId}", reviewId);

            var viewModel = new ApproveReviewDialogViewModel(_logger, _notificationService, reviewId);

            return await _host.ShowDialogWithResultAsync<ApproveReviewDialogView, ApproveReviewDialogViewModel, ApproveReviewDialogResult?>(
                viewModel,
                DialogOptionsFactory.CreateDialogOptions("Approve Review", canResize: false),
                vm => new ApproveReviewDialogResult(
                    Confirmed: true,
                    Message: string.IsNullOrWhiteSpace(vm.Message) ? null : vm.Message.Trim())).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing approve review dialog");
            return null;
        }
    }
}
