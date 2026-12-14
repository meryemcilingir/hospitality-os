/** Permissions of the front desk pages and actions (security-and-authorization.md §4); the API checks them again. */
export const FrontDeskPermissions = {
  view: 'reservations.view',
  create: 'reservations.create',
  cancel: 'reservations.cancel',
  assignRoom: 'reservations.assign-room',
  checkIn: 'stays.check-in',
  checkOut: 'stays.check-out',
  move: 'stays.move',
  extend: 'stays.extend',
  folio: 'folio.view',
  postCharge: 'folio.post-charge',
  reverse: 'folio.reverse',
  payment: 'payments.record',
  nightAudit: 'night-audit.run',
} as const;
