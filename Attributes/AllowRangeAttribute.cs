using System.ComponentModel.DataAnnotations;

namespace Api.JobManagement.Attributes
{
    /// <summary>
    /// Cho phép một trong các giá trị, nếu là null thì bỏ qua
    /// </summary>
    public class AllowRangeAttribute : ValidationAttribute
    {
        public object[] AllowableValues { get; set; } = null!;

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value == null || AllowableValues?.Contains(value) == true)
            {
                return ValidationResult.Success;
            }
            ErrorMessage = "Invalid selected queue";
            var msg = string.Format(ErrorMessage, string.Join(", ", AllowableValues ?? []));
            return new ValidationResult(msg);
        }
    }
}
