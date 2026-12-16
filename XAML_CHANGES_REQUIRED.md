## XAML Changes Required for CompositionDefinitionDialog.xaml

### 1. Remove AutoFill checkbox (around line 234-235)
**Remove these lines:**
```xaml
<CheckBox Content="Auto-fill fields (use sensible defaults)"
          IsChecked="{Binding AutoFill, Mode=TwoWay}" Foreground="#FFBBBBBB" Margin="0,0,0,8" Width="232" />
```

### 2. Adjust StackPanel margin (line 233)
**Change:**
```xaml
<StackPanel Margin="0,22,0,0" Width="279" Height="330">
```
**To:**
```xaml
<StackPanel Margin="0,0,0,0" Width="279" Height="330">
```

### 3. Left-justify Voice/Surface Channel Creation label (around line 367-368)
**Change:**
```xaml
<TextBlock Grid.Row="0" Text="Voice/Surface Channel Creation" Foreground="#FFBBBBBB" FontWeight="Bold"
           Margin="0,-6,10,29" />
```
**To:**
```xaml
<TextBlock Grid.Row="0" Text="Voice/Surface Channel Creation" Foreground="#FFBBBBBB" FontWeight="Bold"
           HorizontalAlignment="Left" Margin="0,0,10,6" />
```

### 4. Fix Attributes ListBox bottom margin (around line 350-354)
**Change:**
```xaml
<ListBox x:Name="AttributesList"
         Width="266"
         Height="200"
         MinHeight="120"
         Background="#FF2D2D30"
         Foreground="White"
         BorderBrush="#E0E0E0"
         Margin="0,6,0,10" HorizontalAlignment="Left" />
```
**To:**
```xaml
<ListBox x:Name="AttributesList"
         Width="266"
         Height="170"
         MinHeight="120"
         Background="#FF2D2D30"
         Foreground="White"
         BorderBrush="#E0E0E0"
         Margin="0,6,0,30" HorizontalAlignment="Left" />
```

### 5. Reduce button heights in footer (around lines 471-476)
**Change:**
```xaml
<Button Content="OK" Width="90" Margin="5,0,10,0" Height="30" 
        Background="Black" Foreground="White" BorderBrush="Transparent" BorderThickness="0"
        IsDefault="True" Click="OK_Click" />
<Button Content="Cancel" Width="90" Margin="0,0,5,0" Height="30"
        Background="Black" Foreground="White" BorderBrush="Transparent" BorderThickness="0"
        IsCancel="True" Click="Cancel_Click" />
```
**To:**
```xaml
<Button Content="OK" Width="90" Margin="5,0,10,0" Height="26" 
        Background="Black" Foreground="White" BorderBrush="Transparent" BorderThickness="0"
        IsDefault="True" Click="OK_Click" />
<Button Content="Cancel" Width="90" Margin="0,0,5,0" Height="26"
        Background="Black" Foreground="White" BorderBrush="Transparent" BorderThickness="0"
        IsCancel="True" Click="Cancel_Click" />
```

### 6. Adjust footer height (around line 469)
**Change:**
```xaml
<Border Grid.Row="1" Background="#FF3E3E42" BorderBrush="#FF555555" BorderThickness="0,1,0,0"
        Padding="10,5" Margin="0" Height="50" HorizontalAlignment="Stretch">
```
**To:**
```xaml
<Border Grid.Row="1" Background="#FF3E3E42" BorderBrush="#FF555555" BorderThickness="0,1,0,0"
        Padding="10,5" Margin="0" Height="46" HorizontalAlignment="Stretch">
```

## Summary of Changes:
- ? Removed AutoFill checkbox
- ? Adjusted margins after checkbox removal  
- ? Left-justified "Voice/Surface Channel Creation" label
- ? Increased Attributes ListBox bottom margin to prevent footer clipping
- ? Reduced OK and Cancel button heights from 30 to 26
- ? Reduced footer height from 50 to 46

## Code-behind changes already completed:
- ? Changed default measures from 333 to 96
- ? Set AutoFill to false in BuildInitData
- ? Fixed syntax error in FindDescendant method
