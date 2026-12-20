export default [
	{
		ignores: [
			'dist/**',
			'.astro/**',
			'node_modules/**',
			'playwright-report/**',
			'test-results/**',
		],
	},
	{
		files: ['**/*.{js,mjs}'],
		languageOptions: {
			ecmaVersion: 2022,
			sourceType: 'module',
		},
		rules: {
			'no-unused-vars': ['error', { argsIgnorePattern: '^_' }],
			'no-undef': 'off',
		},
	},
];
