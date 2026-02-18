Imports System.Threading
Imports System.Collections.Generic
Imports Microsoft.AspNetCore.Builder
Imports Microsoft.AspNetCore.Http
Imports Microsoft.Extensions.DependencyInjection
Imports ReportExplorer.Models
Imports ReportExplorer.Services

Module Program
    Sub Main(args As String())
        Dim builder = WebApplication.CreateBuilder(args)

        builder.Services.Configure(Of OracleSettings)(builder.Configuration.GetSection("Oracle"))
        builder.Services.AddSingleton(Of IReportConfigurationRepository, OracleReportConfigurationRepository)()

        Dim app = builder.Build()

        app.UseDefaultFiles()
        app.UseStaticFiles()

        app.MapGet(
            "/api/report-configurations",
            Async Function(repository As IReportConfigurationRepository, cancellationToken As CancellationToken)
                Dim items = Await repository.GetAllAsync(cancellationToken)
                Return Results.Ok(items)
            End Function)

        app.MapGet(
            "/api/report-configurations/result",
            Async Function(menuNumber As String, reportCode As String, repository As IReportConfigurationRepository, cancellationToken As CancellationToken)
                Try
                    Dim result = Await repository.ExecuteReportAsync(menuNumber, reportCode, cancellationToken)
                    Return Results.Ok(result)
                Catch ex As KeyNotFoundException
                    Return Results.NotFound(New With {.message = ex.Message})
                Catch ex As InvalidOperationException
                    Return Results.BadRequest(New With {.message = ex.Message})
                Catch ex As Exception
                    Return Results.Problem("Failed to execute the selected report query.")
                End Try
            End Function)
        app.MapGet("/api/health", Function() Results.Ok(New With {.status = "ok"}))

        app.Run()
    End Sub
End Module
