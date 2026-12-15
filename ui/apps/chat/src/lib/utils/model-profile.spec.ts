import { ServerModelStatus } from '#lib/enums/index.ts';
import { describe, expect, it } from 'vitest';
import { getModelProfileConflict } from './model-profile.ts';

describe('getModelProfileConflict', () => {
	it('blocks a paired 3090 profile while an individual profile is loaded', () => {
		const result = getModelProfileConflict(
			{ id: 'pair', tags: ['featured', 'profile-conflict:3090-a', 'profile-conflict:3090-b'] },
			[
				{
					id: '3090-a',
					status: { value: ServerModelStatus.LOADED },
					tags: ['profile-conflict:3090-a']
				}
			]
		);

		expect(result).toEqual({ group: '3090-a', modelId: '3090-a' });
	});

	it('allows an independent 4070 profile beside a 3090 profile', () => {
		const result = getModelProfileConflict(
			{ id: '4070', tags: ['profile-conflict:4070'] },
			[
				{
					id: '3090-a',
					status: { value: ServerModelStatus.LOADED },
					tags: ['profile-conflict:3090-a']
				}
			]
		);

		expect(result).toBeNull();
	});

	it('ignores inactive models', () => {
		const result = getModelProfileConflict(
			{ id: 'pair', tags: ['profile-conflict:3090-a'] },
			[
				{
					id: '3090-a',
					status: { value: ServerModelStatus.UNLOADED },
					tags: ['profile-conflict:3090-a']
				}
			]
		);

		expect(result).toBeNull();
	});
});
