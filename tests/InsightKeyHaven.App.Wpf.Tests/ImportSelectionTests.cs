using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.ImportExport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class ImportSelectionTests
{
    [TestMethod]
    public void DuplicateCannotBeReselected()
    {
        var model = new ImportItem { IsDuplicate = true, IsSelectedForImport = false };
        var vm = new ImportItemViewModel(model);
        vm.IsSelected = true;
        Assert.IsFalse(vm.IsSelected);
        Assert.IsFalse(model.IsSelectedForImport);
    }
}
