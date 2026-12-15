import type { IconName } from '@hos/shared/design-tokens';
import { RoomBoardEntry } from '@hos/shared/api-client';

/**
 * Icons, labels and colour classes of the four room dimensions (docs/design/design-tokens.md §3 and §6): occupancy,
 * in-service and no-privacy states stay neutral; cleanliness always shows its stripe, icon and label (also on OOO/OOS
 * rooms); operational and privacy states get their own indicators. Colour = meaning: only states that ask for action
 * (Dirty, Cleaning, OOO, OOS, DND, MUR) are coloured — Clean is neutral, Inspected gets one light accent (a stronger
 * neutral stripe, a secondary icon and label). Labels are translation keys under `board.*`.
 */

export const OCCUPANCY_ICON: Readonly<Record<string, IconName>> = { Vacant: 'bed', Occupied: 'person' };

export const CLEANLINESS_ICON: Readonly<Record<string, IconName>> = {
  Dirty: 'cleaning_services',
  Cleaning: 'autorenew',
  Clean: 'check',
  Inspected: 'verified',
};

/** Text colour of a cleanliness label (on a neutral surface): coloured only where housekeeping has work to do. */
export const CLEANLINESS_TEXT: Readonly<Record<string, string>> = {
  Dirty: 'text-hos-clean-dirty',
  Cleaning: 'text-hos-clean-cleaning',
  Clean: 'text-hos-text-muted',
  Inspected: 'text-hos-text-secondary',
};

/** The leading stripe of a room cell: neutral for Clean, a slightly stronger neutral for Inspected. */
export const CLEANLINESS_STRIPE: Readonly<Record<string, string>> = {
  Dirty: 'border-s-hos-clean-dirty-indicator',
  Cleaning: 'border-s-hos-clean-cleaning-indicator',
  Clean: 'border-s-hos-border',
  Inspected: 'border-s-hos-border-strong',
};

export const OPERATIONAL_ICON: Readonly<Record<string, IconName>> = {
  InService: 'check_circle',
  OutOfOrder: 'block',
  OutOfService: 'build',
};

export const PRIVACY_ICON: Readonly<Record<string, IconName>> = {
  None: 'remove',
  DoNotDisturb: 'do_not_disturb_on',
  MakeUpRoom: 'room_service',
};

export const PRIVACY_TEXT: Readonly<Record<string, string>> = {
  DoNotDisturb: 'text-hos-privacy-dnd',
  MakeUpRoom: 'text-hos-privacy-mur',
};

/** Key of the cleanliness label; `unknown` while Housekeeping has not reported the room. */
export function cleanlinessKey(room: RoomBoardEntry): string {
  return room.cleanliness ?? 'unknown';
}
