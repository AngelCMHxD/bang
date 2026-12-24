<script lang="ts">
import Button from "#lib/components/ui/button/button.svelte";
import * as DropdownMenu from "#lib/components/ui/dropdown-menu/index.js";
import { getLocale, setLocale } from "#lib/paraglide/runtime.js";

const currentLocale = $derived(getLocale());

const locales = {
	en: "English",
	es: "Español",
};
</script>

<DropdownMenu.Root>
	<DropdownMenu.Trigger>
		{#snippet child({ props })}
			<Button {...props}>
				{currentLocale.toUpperCase()}
			</Button>
		{/snippet}
	</DropdownMenu.Trigger>

	<DropdownMenu.Content align="end">
		{#each Object.entries(locales) as [locale, name]}
			<DropdownMenu.Item
				value={locale}
				onclick={() => setLocale(locale as keyof typeof locales)}
				disabled={locale === currentLocale}
				>{name}</DropdownMenu.Item
			>
		{/each}
	</DropdownMenu.Content>
</DropdownMenu.Root>
