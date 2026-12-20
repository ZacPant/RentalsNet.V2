using System;
using System.Globalization;
using System.Threading;
using System.Web.Mvc;

namespace RentalsNet.Helpers
{
    public class Binders
    {
        public class DecimalModelBinder : IModelBinder
        {
            public object BindModel(ControllerContext controllerContext, ModelBindingContext bindingContext)
            {
                var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
                var attemptedValue = valueResult?.AttemptedValue;

                if (string.IsNullOrWhiteSpace(attemptedValue))
                {
                    return bindingContext.ModelMetadata.IsNullableValueType ? (decimal?)null : 0m;
                }

                try
                {
                    var culture = Thread.CurrentThread.CurrentCulture;
                    return decimal.Parse(attemptedValue, NumberStyles.Any, culture);
                }
                catch
                {
                    bindingContext.ModelState.AddModelError(bindingContext.ModelName, "Invalid number format.");
                    return 0m;
                }
            }
        }
        public class GreekDateTimeModelBinder : IModelBinder
        {
            private static readonly string[] formats = new[]
            {
        "dd/MM/yyyy",
        "d/M/yyyy",
        "yyyy-MM-dd",
        "MM/dd/yyyy",
        "dddd, MMMM d, yyyy h:mm tt", // e.g., Monday, September 8, 2025 12:00 AM
        "G", // General date/time pattern
        "g", // General date/time pattern (short)
        "yyyy-MM-ddTHH:mm:ss", // ISO 8601
    };

            public object BindModel(ControllerContext controllerContext, ModelBindingContext bindingContext)
            {
                var value = bindingContext.ValueProvider.GetValue(bindingContext.ModelName)?.AttemptedValue;
                if (string.IsNullOrWhiteSpace(value))
                {
                    return bindingContext.ModelMetadata.IsNullableValueType ? (DateTime?)null : DateTime.MinValue;
                }

                if (DateTime.TryParseExact(value, formats, new CultureInfo("el-GR"), DateTimeStyles.None, out var date) ||
                    DateTime.TryParse(value, new CultureInfo("el-GR"), DateTimeStyles.None, out date))
                {
                    return date;
                }

                bindingContext.ModelState.AddModelError(bindingContext.ModelName, "Invalid date format");
                return bindingContext.ModelMetadata.IsNullableValueType ? (DateTime?)null : DateTime.MinValue;
            }
        }

    }
}
