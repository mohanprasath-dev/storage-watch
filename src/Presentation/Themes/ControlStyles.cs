using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

// Registers clean reusable WPF ControlTemplates and Styles via XAML snippets bound to DesignTokens.
// Zero hard-coded theme colors inside individual screens.
internal static class ControlStyles
{
	internal static void Register(ResourceDictionary dict)
	{
		BrandFonts.EnsureInitialized();

		// Core fonts
		dict["UiFont"] = BrandFonts.Ui;
		dict["MonoFont"] = BrandFonts.Mono;

		string[] xamlBlocks = new string[]
		{
			// Focus visual style
			@"<Style x:Key=""SwFocusVisual"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Control.Template"">
					<Setter.Value>
						<ControlTemplate>
							<Border Margin=""-2"" CornerRadius=""11"" BorderBrush=""{DynamicResource FocusRingBrush}"" BorderThickness=""2"" SnapsToDevicePixels=""True""/>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Primary button (monochrome inverted: white on dark, carbon on light)
			@"<Style x:Key=""SwPrimaryButton"" TargetType=""Button"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource PrimaryBtnBgBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource PrimaryBtnFgBrush}""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""FontWeight"" Value=""Medium""/>
				<Setter Property=""Height"" Value=""40""/>
				<Setter Property=""Padding"" Value=""16,0""/>
				<Setter Property=""BorderThickness"" Value=""0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""Button"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""10"" Padding=""{TemplateBinding Padding}"" SnapsToDevicePixels=""True"">
								<ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource PrimaryBtnHoverBrush}""/>
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.94""/>
								</Trigger>
								<Trigger Property=""IsPressed"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.84""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.42""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Secondary button (bordered neutral)
			@"<Style x:Key=""SwSecondaryButton"" TargetType=""Button"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource SurfaceSecondaryBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtleBrush}""/>
				<Setter Property=""BorderThickness"" Value=""1""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""FontWeight"" Value=""Medium""/>
				<Setter Property=""Height"" Value=""40""/>
				<Setter Property=""Padding"" Value=""14,0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""Button"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""10"" Padding=""{TemplateBinding Padding}"" SnapsToDevicePixels=""True"">
								<ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
									<Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderStrongBrush}""/>
								</Trigger>
								<Trigger Property=""IsPressed"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource PressedBrush}""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Ghost button (minimal transparent action)
			@"<Style x:Key=""SwGhostButton"" TargetType=""Button"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""Transparent""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextSecondaryBrush}""/>
				<Setter Property=""BorderThickness"" Value=""0""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""13""/>
				<Setter Property=""FontWeight"" Value=""Medium""/>
				<Setter Property=""Height"" Value=""34""/>
				<Setter Property=""Padding"" Value=""10,0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""Button"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}"">
								<ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
									<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
								</Trigger>
								<Trigger Property=""IsPressed"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource PressedBrush}""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.4""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Danger / Recycle button (explicit, subtle tinted)
			@"<Style x:Key=""SwDangerButton"" TargetType=""Button"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource CriticalBgBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource CriticalFgBrush}""/>
				<Setter Property=""BorderBrush"" Value=""{DynamicResource CriticalFgBrush}""/>
				<Setter Property=""BorderThickness"" Value=""1""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""FontWeight"" Value=""Medium""/>
				<Setter Property=""Height"" Value=""40""/>
				<Setter Property=""Padding"" Value=""16,0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""Button"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""10"" Padding=""{TemplateBinding Padding}"">
								<ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.88""/>
								</Trigger>
								<Trigger Property=""IsPressed"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.78""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.4""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Icon button (40x40 default)
			@"<Style x:Key=""SwIconButton"" TargetType=""Button"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""Transparent""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextSecondaryBrush}""/>
				<Setter Property=""Width"" Value=""38""/>
				<Setter Property=""Height"" Value=""38""/>
				<Setter Property=""BorderThickness"" Value=""0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""Button"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""10"">
								<ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
									<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
								</Trigger>
								<Trigger Property=""IsPressed"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource PressedBrush}""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.38""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// TextBox
			@"<Style x:Key=""SwTextBox"" TargetType=""TextBox"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource InputBgBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""CaretBrush"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtleBrush}""/>
				<Setter Property=""BorderThickness"" Value=""1""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""Padding"" Value=""12,5""/>
				<Setter Property=""VerticalContentAlignment"" Value=""Center""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""TextBox"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""10"" SnapsToDevicePixels=""True"">
								<ScrollViewer x:Name=""PART_ContentHost"" Margin=""{TemplateBinding Padding}"" VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderStrongBrush}""/>
								</Trigger>
								<Trigger Property=""IsFocused"" Value=""True"">
									<Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource FocusRingBrush}""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""bd"" Property=""Opacity"" Value=""0.5""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// ToggleSwitch style for CheckBox
			@"<Style x:Key=""SwToggleSwitch"" TargetType=""CheckBox"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""CheckBox"">
							<StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
								<Border x:Name=""track"" Width=""42"" Height=""24"" CornerRadius=""12"" Background=""{DynamicResource BarTrackBrush}"" BorderBrush=""{DynamicResource BorderStrongBrush}"" BorderThickness=""1"" VerticalAlignment=""Center"">
									<Ellipse x:Name=""thumb"" Width=""16"" Height=""16"" Fill=""{DynamicResource SurfacePrimaryBrush}"" HorizontalAlignment=""Left"" Margin=""3,0,0,0"" VerticalAlignment=""Center""/>
								</Border>
								<ContentPresenter Margin=""10,0,0,0"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
							</StackPanel>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsChecked"" Value=""True"">
									<Setter TargetName=""track"" Property=""Background"" Value=""{DynamicResource PrimaryBtnBgBrush}""/>
									<Setter TargetName=""track"" Property=""BorderBrush"" Value=""{DynamicResource PrimaryBtnBgBrush}""/>
									<Setter TargetName=""thumb"" Property=""Fill"" Value=""{DynamicResource PrimaryBtnFgBrush}""/>
									<Setter TargetName=""thumb"" Property=""HorizontalAlignment"" Value=""Right""/>
									<Setter TargetName=""thumb"" Property=""Margin"" Value=""0,0,3,0""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""track"" Property=""Opacity"" Value=""0.45""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// Standard CheckBox
			@"<Style x:Key=""SwCheckBox"" TargetType=""CheckBox"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""14""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""CheckBox"">
							<StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
								<Border x:Name=""box"" Width=""18"" Height=""18"" CornerRadius=""5"" Background=""{DynamicResource InputBgBrush}"" BorderBrush=""{DynamicResource BorderStrongBrush}"" BorderThickness=""1.5"" VerticalAlignment=""Center"">
									<Path x:Name=""check"" Data=""M 3,9 L 7,13 L 15,4"" Stroke=""{DynamicResource PrimaryBtnFgBrush}"" StrokeThickness=""2.2"" StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"" StrokeLineJoin=""Round"" Visibility=""Collapsed"" Stretch=""Uniform"" Margin=""3""/>
								</Border>
								<ContentPresenter Margin=""8,0,0,0"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
							</StackPanel>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsChecked"" Value=""True"">
									<Setter TargetName=""box"" Property=""Background"" Value=""{DynamicResource PrimaryBtnBgBrush}""/>
									<Setter TargetName=""box"" Property=""BorderBrush"" Value=""{DynamicResource PrimaryBtnBgBrush}""/>
									<Setter TargetName=""check"" Property=""Visibility"" Value=""Visible""/>
								</Trigger>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""box"" Property=""BorderBrush"" Value=""{DynamicResource FocusRingBrush}""/>
								</Trigger>
								<Trigger Property=""IsEnabled"" Value=""False"">
									<Setter TargetName=""box"" Property=""Opacity"" Value=""0.45""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// ComboBox (themed Dropdown)
			@"<Style x:Key=""SwComboBox"" TargetType=""ComboBox"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource SurfaceSecondaryBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtleBrush}""/>
				<Setter Property=""BorderThickness"" Value=""1""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""13""/>
				<Setter Property=""Height"" Value=""36""/>
				<Setter Property=""Padding"" Value=""12,0,28,0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""FocusVisualStyle"" Value=""{StaticResource SwFocusVisual}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""ComboBox"">
							<Grid>
								<ToggleButton x:Name=""ToggleButton"" Focusable=""False"" ClickMode=""Press"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
									<ToggleButton.Template>
										<ControlTemplate TargetType=""ToggleButton"">
											<Border x:Name=""bd"" Background=""{DynamicResource SurfaceSecondaryBrush}"" BorderBrush=""{DynamicResource BorderSubtleBrush}"" BorderThickness=""1"" CornerRadius=""10"">
												<Path HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,10,0"" Data=""M 0,0 L 4,4 L 8,0"" Stroke=""{DynamicResource TextSecondaryBrush}"" StrokeThickness=""1.6"" StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"" StrokeLineJoin=""Round""/>
											</Border>
											<ControlTemplate.Triggers>
												<Trigger Property=""IsMouseOver"" Value=""True"">
													<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
													<Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderStrongBrush}""/>
												</Trigger>
											</ControlTemplate.Triggers>
										</ControlTemplate>
									</ToggleButton.Template>
								</ToggleButton>
								<Border x:Name=""focusBorder"" IsHitTestVisible=""False"" CornerRadius=""10"" BorderBrush=""Transparent"" BorderThickness=""2""/>
								<ContentPresenter x:Name=""ContentSite"" IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" Margin=""{TemplateBinding Padding}"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
								<Popup x:Name=""Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Fade"">
									<Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""320"" Margin=""0,4,0,0"" Background=""{DynamicResource SurfaceElevatedBrush}"" BorderBrush=""{DynamicResource BorderSubtleBrush}"" BorderThickness=""1"" CornerRadius=""10"" Padding=""4"">
										<ScrollViewer VerticalScrollBarVisibility=""Auto"">
											<StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Contained""/>
										</ScrollViewer>
									</Border>
								</Popup>
							</Grid>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsKeyboardFocusWithin"" Value=""True"">
									<Setter TargetName=""focusBorder"" Property=""BorderBrush"" Value=""{DynamicResource FocusRingBrush}""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
				<Setter Property=""ItemContainerStyle"">
					<Setter.Value>
						<Style TargetType=""ComboBoxItem"">
							<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
							<Setter Property=""Padding"" Value=""10,7""/>
							<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
							<Setter Property=""FontSize"" Value=""13""/>
							<Setter Property=""Cursor"" Value=""Hand""/>
							<Setter Property=""Template"">
								<Setter.Value>
									<ControlTemplate TargetType=""ComboBoxItem"">
										<Border x:Name=""bd"" Background=""Transparent"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
											<ContentPresenter/>
										</Border>
										<ControlTemplate.Triggers>
											<Trigger Property=""IsHighlighted"" Value=""True"">
												<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
											</Trigger>
											<Trigger Property=""IsSelected"" Value=""True"">
												<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource SelectedBrush}""/>
											</Trigger>
										</ControlTemplate.Triggers>
									</ControlTemplate>
								</Setter.Value>
							</Setter>
						</Style>
					</Setter.Value>
				</Setter>
			</Style>",

			// Minimalist themed ScrollBar
			@"<Style TargetType=""ScrollBar"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""Transparent""/>
				<Setter Property=""Width"" Value=""8""/>
				<Setter Property=""MinWidth"" Value=""8""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""ScrollBar"">
							<Grid Background=""Transparent"">
								<Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
									<Track.Thumb>
										<Thumb>
											<Thumb.Template>
												<ControlTemplate TargetType=""Thumb"">
													<Border x:Name=""tb"" Background=""{DynamicResource ScrollThumbBrush}"" CornerRadius=""4"" Margin=""1,2""/>
													<ControlTemplate.Triggers>
														<Trigger Property=""IsMouseOver"" Value=""True"">
															<Setter TargetName=""tb"" Property=""Background"" Value=""{DynamicResource ScrollThumbHoverBrush}""/>
														</Trigger>
													</ControlTemplate.Triggers>
												</ControlTemplate>
											</Thumb.Template>
										</Thumb>
									</Track.Thumb>
								</Track>
							</Grid>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
				<Style.Triggers>
					<Trigger Property=""Orientation"" Value=""Horizontal"">
						<Setter Property=""Width"" Value=""Auto""/>
						<Setter Property=""MinWidth"" Value=""0""/>
						<Setter Property=""Height"" Value=""8""/>
						<Setter Property=""MinHeight"" Value=""8""/>
						<Setter Property=""Template"">
							<Setter.Value>
								<ControlTemplate TargetType=""ScrollBar"">
									<Grid Background=""Transparent"">
										<Track x:Name=""PART_Track"" IsDirectionReversed=""False"">
											<Track.Thumb>
												<Thumb>
													<Thumb.Template>
														<ControlTemplate TargetType=""Thumb"">
															<Border x:Name=""tb"" Background=""{DynamicResource ScrollThumbBrush}"" CornerRadius=""4"" Margin=""2,1""/>
															<ControlTemplate.Triggers>
																<Trigger Property=""IsMouseOver"" Value=""True"">
																	<Setter TargetName=""tb"" Property=""Background"" Value=""{DynamicResource ScrollThumbHoverBrush}""/>
																</Trigger>
															</ControlTemplate.Triggers>
														</ControlTemplate>
													</Thumb.Template>
												</Thumb>
											</Track.Thumb>
										</Track>
									</Grid>
								</ControlTemplate>
							</Setter.Value>
						</Setter>
					</Trigger>
				</Style.Triggers>
			</Style>",

			// ToolTip
			@"<Style TargetType=""ToolTip"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource SurfaceElevatedBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtleBrush}""/>
				<Setter Property=""BorderThickness"" Value=""1""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""12""/>
				<Setter Property=""Padding"" Value=""10,6""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""ToolTip"">
							<Border Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}"">
								<ContentPresenter/>
							</Border>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>",

			// ProgressBar
			@"<Style x:Key=""SwProgressBar"" TargetType=""ProgressBar"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Height"" Value=""6""/>
				<Setter Property=""Background"" Value=""{DynamicResource BarTrackBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource BrandPowderBlueBrush}""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""ProgressBar"">
							<Border x:Name=""PART_Track"" Background=""{TemplateBinding Background}"" CornerRadius=""3"" ClipToBounds=""True"">
								<Border x:Name=""PART_Indicator"" HorizontalAlignment=""Left"" Background=""{TemplateBinding Foreground}"" CornerRadius=""3""/>
							</Border>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>"
		};

		for (int i = 0; i < xamlBlocks.Length; i++)
		{
			object parsed = XamlReader.Parse(xamlBlocks[i]);
			Style style = parsed as Style;
			if (style != null)
			{
				string key = ExtractKey(xamlBlocks[i]);
				if (key != null)
					dict[key] = style;
				else if (style.TargetType != null)
					dict[style.TargetType] = style;
			}
		}
	}

	private static string ExtractKey(string xaml)
	{
		const string marker = "x:Key=\"";
		int idx = xaml.IndexOf(marker, StringComparison.Ordinal);
		if (idx < 0) return null;
		int start = idx + marker.Length;
		int end = xaml.IndexOf('"', start);
		if (end <= start) return null;
		return xaml.Substring(start, end - start);
	}
}
