<script lang="ts">
import "./layout.css";
import { ModeWatcher } from "mode-watcher";
import LocaleSwitcher from "#lib/components/layout/LocaleSwitcher.svelte";
import ThemeToggle from "#lib/components/layout/ThemeToggle.svelte";
import Button from "#lib/components/ui/button/button.svelte";
import { m } from "#lib/paraglide/messages.js";
import type { LayoutProps } from "./$types";

let { children }: LayoutProps = $props();
</script>

<svelte:head>
	<link rel="icon" type="image/svg+xml" href="/bang-logo.svg">
</svelte:head>

<ModeWatcher defaultMode="dark" />
<div class="bg-background text-foreground">
	<header class="border-b mb-4">
		<div class="flex flex-row justify-between m-2 items-center ml-4 mr-6">
			<div class="flex flex-row gap-2 items-center">
				<a href="/" class="pr-4">
					<img src="/bang-logo.svg" alt="Bang Logo" class="h-18 w-18">
				</a>

				<Button type="button" variant="ghost" href="/rankings"
					>{m["nav.rankings"]()}</Button
				>
			</div>

			<div class="flex flex-row gap-2 items-center">
				<LocaleSwitcher />
				<ThemeToggle />
			</div>
		</div>
	</header>

	<main>
		{@render children()}
	</main>
</div>
