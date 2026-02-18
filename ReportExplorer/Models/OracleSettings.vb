Namespace Models
    Public Class OracleSettings
        Public Property ConnectionString As String = String.Empty
        Public Property ProviderInvariantName As String = String.Empty
        Public Property ProviderFactoryType As String = "Oracle.ManagedDataAccess.Client.OracleClientFactory, Oracle.ManagedDataAccess"
        Public Property TableName As String = "Report Configuration Table"
        Public Property TableSchema As String = String.Empty
        Public Property UseSampleDataWhenUnavailable As Boolean = False
        Public Property MaxResultRows As Integer = 200
        Public Property QueryTimeoutSeconds As Integer = 60
        Public Property Columns As OracleColumnSettings = New OracleColumnSettings()
    End Class

    Public Class OracleColumnSettings
        Public Property MenuNumber As String = "Menu Number"
        Public Property ReportCode As String = "Report Code"
        Public Property ReportName As String = "Report Name"
        Public Property Query As String = "Query"
    End Class
End Namespace
