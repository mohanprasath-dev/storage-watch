import { Component, type ErrorInfo, type ReactNode } from 'react';
import { AlertTriangle, RotateCcw } from 'lucide-react';

interface ErrorFallbackProps {
	title?: string;
	message?: string;
	onRetry?: () => void;
}

export function ErrorFallback({
	title = 'Unable to load interactive view',
	message = 'Something went wrong while initializing this component. You can retry without leaving the page.',
	onRetry,
}: ErrorFallbackProps) {
	return (
		<div
			className="rounded-[20px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 text-center space-y-4"
			role="alert"
		>
			<div className="mx-auto flex h-11 w-11 items-center justify-center rounded-full sw-pastel-yellow">
				<AlertTriangle size={20} aria-hidden="true" />
			</div>
			<div className="space-y-1.5">
				<h3 className="m-0 text-base font-semibold text-[var(--text-primary)]">{title}</h3>
				<p className="m-0 text-sm text-[var(--text-secondary)] max-w-md mx-auto">{message}</p>
			</div>
			{onRetry && (
				<button type="button" onClick={onRetry} className="sw-btn-secondary text-sm">
					<RotateCcw size={15} aria-hidden="true" />
					Try again
				</button>
			)}
		</div>
	);
}

interface BoundaryProps {
	children: ReactNode;
	fallbackTitle?: string;
	fallbackMessage?: string;
}

interface BoundaryState {
	hasError: boolean;
}

export class SectionErrorBoundary extends Component<BoundaryProps, BoundaryState> {
	state: BoundaryState = { hasError: false };

	static getDerivedStateFromError(): BoundaryState {
		return { hasError: true };
	}

	componentDidCatch(_error: Error, _info: ErrorInfo) {
		// Intentionally swallow into fallback UI without logging sensitive info
	}

	handleRetry = () => {
		this.setState({ hasError: false });
	};

	render() {
		if (this.state.hasError) {
			return (
				<ErrorFallback
					title={this.props.fallbackTitle}
					message={this.props.fallbackMessage}
					onRetry={this.handleRetry}
				/>
			);
		}
		return this.props.children;
	}
}

export function SkeletonDashboard() {
	return (
		<div
			className="rounded-[24px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 space-y-5"
			aria-hidden="true"
		>
			<div className="flex items-center justify-between gap-4">
				<div className="sw-skeleton h-5 w-44" />
				<div className="sw-skeleton h-8 w-24 rounded-lg" />
			</div>
			<div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
				<div className="sw-skeleton h-20 rounded-[14px]" />
				<div className="sw-skeleton h-20 rounded-[14px]" />
				<div className="sw-skeleton h-20 rounded-[14px]" />
				<div className="sw-skeleton h-20 rounded-[14px]" />
			</div>
			<div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
				<div className="lg:col-span-7 sw-skeleton h-36 rounded-[14px]" />
				<div className="lg:col-span-5 sw-skeleton h-36 rounded-[14px]" />
			</div>
		</div>
	);
}
