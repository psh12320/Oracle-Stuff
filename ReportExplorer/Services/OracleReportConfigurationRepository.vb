Imports System.Threading
Imports System.Threading.Tasks
Imports System.Data.Common
Imports System.Globalization
Imports System.Linq
Imports System.Reflection
Imports Microsoft.Extensions.Logging
Imports Microsoft.Extensions.Options
Imports ReportExplorer.Models

Namespace Services
    Public Class OracleReportConfigurationRepository
        Implements IReportConfigurationRepository

        Private ReadOnly _settings As OracleSettings
        Private ReadOnly _logger As ILogger(Of OracleReportConfigurationRepository)

        Public Sub New(
            options As IOptions(Of OracleSettings),
            logger As ILogger(Of OracleReportConfigurationRepository))

            _settings = options.Value
            _logger = logger
        End Sub

        Public Async Function GetAllAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of ReportConfigurationItem)) Implements IReportConfigurationRepository.GetAllAsync
            If String.IsNullOrWhiteSpace(_settings.ConnectionString) Then
                _logger.LogWarning("Oracle connection string is not configured. Returning sample data.")
                Return GetSampleData()
            End If

            Dim items As New List(Of ReportConfigurationItem)()
            Dim queryText = BuildSelectQuery()

            Try
                Dim providerFactory = CreateProviderFactory()

                Using connection = providerFactory.CreateConnection()
                    If connection Is Nothing Then
                        Throw New InvalidOperationException("The configured provider factory did not create a connection instance.")
                    End If

                    connection.ConnectionString = _settings.ConnectionString
                    Await connection.OpenAsync(cancellationToken)

                    Using command = connection.CreateCommand()
                        If command Is Nothing Then
                            Throw New InvalidOperationException("The configured provider factory did not create a command instance.")
                        End If

                        command.CommandText = queryText

                        Using reader = Await command.ExecuteReaderAsync(cancellationToken)
                            While Await reader.ReadAsync(cancellationToken)
                                items.Add(New ReportConfigurationItem With {
                                    .MenuNumber = ReadAsString(reader, 0),
                                    .ReportCode = ReadAsString(reader, 1),
                                    .ReportName = ReadAsString(reader, 2),
                                    .SqlQuery = ReadAsString(reader, 3)
                                })
                            End While
                        End Using
                    End Using
                End Using

                Return items
            Catch ex As Exception
                _logger.LogError(ex, "Failed to read report configuration table from Oracle.")

                If _settings.UseSampleDataWhenUnavailable Then
                    Return GetSampleData()
                End If

                Throw
            End Try
        End Function

        Public Async Function ExecuteReportAsync(
            menuNumber As String,
            reportCode As String,
            cancellationToken As CancellationToken) As Task(Of ReportExecutionResult) Implements IReportConfigurationRepository.ExecuteReportAsync

            Dim reportConfigurations = Await GetAllAsync(cancellationToken)
            Dim selectedConfiguration = reportConfigurations.FirstOrDefault(
                Function(item)
                    Return String.Equals(item.MenuNumber, menuNumber, StringComparison.OrdinalIgnoreCase) AndAlso
                           String.Equals(item.ReportCode, reportCode, StringComparison.OrdinalIgnoreCase)
                End Function)

            If selectedConfiguration Is Nothing Then
                Throw New KeyNotFoundException("Selected report configuration was not found.")
            End If

            Dim executableQuery = NormalizeExecutableQuery(selectedConfiguration.SqlQuery)

            If String.IsNullOrWhiteSpace(_settings.ConnectionString) Then
                Return GetSampleExecutionResult(selectedConfiguration)
            End If

            Try
                Dim providerFactory = CreateProviderFactory()
                Dim columns As New List(Of String)()
                Dim rows As New List(Of IReadOnlyList(Of String))()
                Dim maxRows = Math.Max(1, _settings.MaxResultRows)
                Dim truncated = False

                Using connection = providerFactory.CreateConnection()
                    If connection Is Nothing Then
                        Throw New InvalidOperationException("The configured provider factory did not create a connection instance.")
                    End If

                    connection.ConnectionString = _settings.ConnectionString
                    Await connection.OpenAsync(cancellationToken)

                    Using command = connection.CreateCommand()
                        If command Is Nothing Then
                            Throw New InvalidOperationException("The configured provider factory did not create a command instance.")
                        End If

                        command.CommandText = executableQuery
                        command.CommandTimeout = Math.Max(5, _settings.QueryTimeoutSeconds)

                        Using reader = Await command.ExecuteReaderAsync(cancellationToken)
                            For columnIndex = 0 To reader.FieldCount - 1
                                columns.Add(reader.GetName(columnIndex))
                            Next

                            While rows.Count < maxRows AndAlso Await reader.ReadAsync(cancellationToken)
                                Dim row As New List(Of String)(reader.FieldCount)
                                For columnIndex = 0 To reader.FieldCount - 1
                                    row.Add(ReadAsString(reader, columnIndex))
                                Next
                                rows.Add(row)
                            End While

                            If rows.Count = maxRows Then
                                truncated = Await reader.ReadAsync(cancellationToken)
                            End If
                        End Using
                    End Using
                End Using

                Return New ReportExecutionResult With {
                    .MenuNumber = selectedConfiguration.MenuNumber,
                    .ReportCode = selectedConfiguration.ReportCode,
                    .ReportName = selectedConfiguration.ReportName,
                    .SqlQuery = selectedConfiguration.SqlQuery,
                    .Columns = columns,
                    .Rows = rows,
                    .Truncated = truncated,
                    .MaxRows = maxRows
                }
            Catch ex As Exception
                _logger.LogError(ex, "Failed to execute report query for report code {ReportCode}.", selectedConfiguration.ReportCode)

                If _settings.UseSampleDataWhenUnavailable Then
                    Return GetSampleExecutionResult(selectedConfiguration)
                End If

                Throw
            End Try
        End Function

        Private Function CreateProviderFactory() As DbProviderFactory
            Dim providerInvariant = _settings.ProviderInvariantName?.Trim()
            If Not String.IsNullOrWhiteSpace(providerInvariant) Then
                Return DbProviderFactories.GetFactory(providerInvariant)
            End If

            Dim providerFactoryTypeName = _settings.ProviderFactoryType?.Trim()
            If String.IsNullOrWhiteSpace(providerFactoryTypeName) Then
                Throw New InvalidOperationException(
                    "No DB provider is configured. Set Oracle.ProviderInvariantName or Oracle.ProviderFactoryType in appsettings.json.")
            End If

            Dim providerType = Type.GetType(providerFactoryTypeName, throwOnError:=False)
            If providerType Is Nothing Then
                Throw New InvalidOperationException(
                    $"Unable to load provider type '{providerFactoryTypeName}'. Make sure the provider assembly is installed.")
            End If

            Dim instanceProperty = providerType.GetProperty("Instance", BindingFlags.Public Or BindingFlags.Static)
            If instanceProperty Is Nothing Then
                Throw New InvalidOperationException(
                    $"Provider type '{providerFactoryTypeName}' does not expose a static Instance property.")
            End If

            Dim instance = instanceProperty.GetValue(Nothing)
            Dim factory = TryCast(instance, DbProviderFactory)

            If factory Is Nothing Then
                Throw New InvalidOperationException(
                    $"Provider type '{providerFactoryTypeName}' Instance is not a DbProviderFactory.")
            End If

            Return factory
        End Function

        Private Function BuildSelectQuery() As String
            Dim menuNumberColumn = QuoteIdentifier(_settings.Columns.MenuNumber)
            Dim reportCodeColumn = QuoteIdentifier(_settings.Columns.ReportCode)
            Dim reportNameColumn = QuoteIdentifier(_settings.Columns.ReportName)
            Dim queryColumn = QuoteIdentifier(_settings.Columns.Query)
            Dim qualifiedTableName = BuildQualifiedTableName()

            Return $"SELECT {menuNumberColumn} AS MENU_NUMBER, {reportCodeColumn} AS REPORT_CODE, {reportNameColumn} AS REPORT_NAME, {queryColumn} AS REPORT_QUERY " &
                   $"FROM {qualifiedTableName} " &
                   $"ORDER BY {menuNumberColumn}, {reportNameColumn}"
        End Function

        Private Function BuildQualifiedTableName() As String
            Dim tableName = QuoteIdentifier(_settings.TableName)

            If String.IsNullOrWhiteSpace(_settings.TableSchema) Then
                Return tableName
            End If

            Return $"{QuoteIdentifier(_settings.TableSchema)}.{tableName}"
        End Function

        Private Shared Function QuoteIdentifier(identifier As String) As String
            Dim sanitizedIdentifier = If(identifier, String.Empty).Trim()

            If sanitizedIdentifier.Length = 0 Then
                Throw New InvalidOperationException("Table and column names in Oracle settings cannot be empty.")
            End If

            sanitizedIdentifier = sanitizedIdentifier.Replace("""", """""")
            Return $"""{sanitizedIdentifier}"""
        End Function

        Private Shared Function ReadAsString(reader As DbDataReader, ordinal As Integer) As String
            If reader.IsDBNull(ordinal) Then
                Return String.Empty
            End If

            Dim value = reader.GetValue(ordinal)

            If TypeOf value Is DateTime Then
                Return DirectCast(value, DateTime).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            End If

            If TypeOf value Is IFormattable Then
                Return DirectCast(value, IFormattable).ToString(Nothing, CultureInfo.InvariantCulture)
            End If

            Return value.ToString()
        End Function

        Private Shared Function NormalizeExecutableQuery(query As String) As String
            If String.IsNullOrWhiteSpace(query) Then
                Throw New InvalidOperationException("The selected report has an empty SQL query.")
            End If

            Dim normalizedQuery = query.Trim()
            While normalizedQuery.EndsWith(";", StringComparison.Ordinal)
                normalizedQuery = normalizedQuery.Substring(0, normalizedQuery.Length - 1).TrimEnd()
            End While

            Dim uppercaseQuery = normalizedQuery.ToUpperInvariant()
            If Not uppercaseQuery.StartsWith("SELECT ", StringComparison.Ordinal) AndAlso
               Not uppercaseQuery.Equals("SELECT", StringComparison.Ordinal) AndAlso
               Not uppercaseQuery.StartsWith("WITH ", StringComparison.Ordinal) Then
                Throw New InvalidOperationException("Only SELECT or WITH queries can be executed from this screen.")
            End If

            Return normalizedQuery
        End Function

        Private Function GetSampleExecutionResult(report As ReportConfigurationItem) As ReportExecutionResult
            Dim columns As IReadOnlyList(Of String)
            Dim rows As IReadOnlyList(Of IReadOnlyList(Of String))
            Dim reportCode = report.ReportCode.ToUpperInvariant()

            Select Case reportCode
                Case "RPT-001"
                    columns = New List(Of String) From {"SALE_DATE", "TOTAL_SALES"}
                    rows = New List(Of IReadOnlyList(Of String)) From {
                        New List(Of String) From {"2026-02-17", "120934.55"},
                        New List(Of String) From {"2026-02-16", "117380.42"},
                        New List(Of String) From {"2026-02-15", "103220.10"}
                    }
                Case "RPT-002"
                    columns = New List(Of String) From {"CUSTOMER_ID", "CUSTOMER_NAME", "LIFETIME_VALUE"}
                    rows = New List(Of IReadOnlyList(Of String)) From {
                        New List(Of String) From {"C-104", "Northwind Stores", "892213.20"},
                        New List(Of String) From {"C-067", "Sunrise Retail", "751480.00"},
                        New List(Of String) From {"C-244", "Orion Mart", "734992.84"}
                    }
                Case "RPT-101"
                    columns = New List(Of String) From {"ITEM_CODE", "ITEM_NAME", "QUANTITY_ON_HAND", "REORDER_LEVEL"}
                    rows = New List(Of IReadOnlyList(Of String)) From {
                        New List(Of String) From {"ITM-778", "Barcode Scanner", "7", "10"},
                        New List(Of String) From {"ITM-402", "Thermal Printer", "4", "8"},
                        New List(Of String) From {"ITM-129", "Receipt Paper Roll", "95", "120"}
                    }
                Case "RPT-201"
                    columns = New List(Of String) From {"CUSTOMER_NAME", "INVOICE_NUMBER", "DUE_DATE", "BALANCE_AMOUNT"}
                    rows = New List(Of IReadOnlyList(Of String)) From {
                        New List(Of String) From {"Kappa Supplies", "INV-7932", "2026-01-27", "15220.00"},
                        New List(Of String) From {"Vista Foods", "INV-8104", "2026-01-30", "9420.50"},
                        New List(Of String) From {"Delta Hardware", "INV-8169", "2026-02-04", "6310.00"}
                    }
                Case Else
                    columns = New List(Of String) From {"MESSAGE"}
                    rows = New List(Of IReadOnlyList(Of String)) From {
                        New List(Of String) From {"No sample output configured for this report code."}
                    }
            End Select

            Return New ReportExecutionResult With {
                .MenuNumber = report.MenuNumber,
                .ReportCode = report.ReportCode,
                .ReportName = report.ReportName,
                .SqlQuery = report.SqlQuery,
                .Columns = columns,
                .Rows = rows,
                .Truncated = False,
                .MaxRows = Math.Max(1, _settings.MaxResultRows)
            }
        End Function

        Private Shared Function GetSampleData() As IReadOnlyList(Of ReportConfigurationItem)
            Return New List(Of ReportConfigurationItem) From {
                New ReportConfigurationItem With {
                    .MenuNumber = "M1",
                    .ReportCode = "RPT-001",
                    .ReportName = "Daily Sales Summary",
                    .SqlQuery = "SELECT sale_date, SUM(total_amount) AS total_sales FROM sales_transactions GROUP BY sale_date ORDER BY sale_date DESC"
                },
                New ReportConfigurationItem With {
                    .MenuNumber = "M1",
                    .ReportCode = "RPT-002",
                    .ReportName = "Top Customers",
                    .SqlQuery = "SELECT customer_id, customer_name, SUM(total_amount) AS lifetime_value FROM sales_transactions GROUP BY customer_id, customer_name ORDER BY lifetime_value DESC FETCH FIRST 25 ROWS ONLY"
                },
                New ReportConfigurationItem With {
                    .MenuNumber = "M2",
                    .ReportCode = "RPT-101",
                    .ReportName = "Inventory Health",
                    .SqlQuery = "SELECT item_code, item_name, quantity_on_hand, reorder_level FROM inventory_master WHERE quantity_on_hand < reorder_level ORDER BY item_name"
                },
                New ReportConfigurationItem With {
                    .MenuNumber = "M3",
                    .ReportCode = "RPT-201",
                    .ReportName = "Receivables Aging",
                    .SqlQuery = "SELECT customer_name, invoice_number, due_date, balance_amount FROM receivables WHERE balance_amount > 0 ORDER BY due_date ASC"
                }
            }
        End Function
    End Class
End Namespace
