using System;

namespace Zylafaun.Models
{
 public enum FunctionCurveChangeType { AddedOrUpdated, Removed }

 public sealed class FunctionCurveChangedEventArgs : EventArgs
 {
 public int ChannelId { get; }
 public string Name { get; }
 public FunctionCurveChangeType ChangeType { get; }
 public object? OldCurve { get; }
 public object? NewCurve { get; }
 public FunctionCurveChangedEventArgs(int channelId, string name, FunctionCurveChangeType changeType, object? oldCurve, object? newCurve)
 {
 ChannelId = channelId; Name = name; ChangeType = changeType; OldCurve = oldCurve; NewCurve = newCurve;
 }
 }
}
