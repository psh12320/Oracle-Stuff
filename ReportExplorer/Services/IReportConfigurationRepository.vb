Imports System.Threading
Imports System.Threading.Tasks
Imports ReportExplorer.Models

Namespace Services
    Public Interface IReportConfigurationRepository
        Function GetAllAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of ReportConfigurationItem))
        Function ExecuteReportAsync(
            menuNumber As String,
            reportCode As String,
            cancellationToken As CancellationToken) As Task(Of ReportExecutionResult)
    End Interface
End Namespace
