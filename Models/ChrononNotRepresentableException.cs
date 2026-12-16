using System;

namespace Zylafaun.Models
{
 /// <summary>
 /// Domain exception thrown when a Chronon value cannot be represented as a valid MetricLength under the current policy.
 /// </summary>
 public sealed class ChrononNotRepresentableException : Exception
 {
 public ChrononNotRepresentableException() { }
 public ChrononNotRepresentableException(string message) : base(message) { }
 public ChrononNotRepresentableException(string message, Exception inner) : base(message, inner) { }
 }
}
