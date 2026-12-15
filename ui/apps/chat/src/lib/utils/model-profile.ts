import { ServerModelStatus } from '#lib/enums/index.ts';

const PROFILE_CONFLICT_PREFIX = 'profile-conflict:';

type ProfileModel = {
	id: string;
	status?: { value?: ServerModelStatus };
	tags?: string[];
};

export type ModelProfileConflict = {
	group: string;
	modelId: string;
};

function conflictGroups(tags: readonly string[] | undefined): Set<string> {
	return new Set(
		(tags ?? [])
			.filter((tag) => tag.startsWith(PROFILE_CONFLICT_PREFIX))
			.map((tag) => tag.slice(PROFILE_CONFLICT_PREFIX.length))
			.filter(Boolean)
	);
}

/**
 * Finds a running profile that shares an exclusive hardware group with the
 * candidate. The router independently enforces this rule; this helper makes
 * the reason visible before the request is sent.
 */
export function getModelProfileConflict(
	candidate: ProfileModel | undefined,
	models: readonly ProfileModel[]
): ModelProfileConflict | null {
	if (!candidate) return null;

	const candidateGroups = conflictGroups(candidate.tags);

	if (candidateGroups.size === 0) return null;

	for (const model of models) {
		if (
			model.id === candidate.id ||
			(model.status?.value !== ServerModelStatus.LOADED &&
				model.status?.value !== ServerModelStatus.LOADING &&
				model.status?.value !== ServerModelStatus.SLEEPING)
		) {
			continue;
		}

		for (const group of conflictGroups(model.tags)) {
			if (candidateGroups.has(group)) return { group, modelId: model.id };
		}
	}

	return null;
}
