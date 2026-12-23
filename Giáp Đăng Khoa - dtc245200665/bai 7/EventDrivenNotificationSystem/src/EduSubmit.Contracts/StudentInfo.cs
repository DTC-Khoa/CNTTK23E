namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "DTC245200665";
    public static string Tag => $"[{Mssv}]";
    public static int FirstSubmissionId => int.Parse(Mssv[^4..], System.Globalization.CultureInfo.InvariantCulture) * 100 + 1;
}
