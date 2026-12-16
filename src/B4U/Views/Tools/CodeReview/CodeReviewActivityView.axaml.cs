using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools.CodeReview;

public partial class CodeReviewActivityView : ReactiveUserControl<CodeReviewDocumentViewModel>
{
    public CodeReviewActivityView()
    {
        InitializeComponent();
    }
}
