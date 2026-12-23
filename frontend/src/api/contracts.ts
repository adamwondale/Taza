export const roles = [
  'firstManager', 'secondManager', 'designer', 'accountant', 'printLead',
  'printOperator', 'garmentLead', 'garmentOperator', 'systemAdmin',
] as const;

export type Role = typeof roles[number];
export type CalendarPreference = 'ethiopian' | 'gregorian';

export type LoginRequest = { userName: string; password: string; rememberDevice?: boolean };
export type AuthUser = {
  id: string;
  userName: string;
  name: string;
  role: Role;
  floor: number;
  language: string;
  calendarPref: string;
  permissions: readonly string[];
};
export type AuthResponse = { accessToken: string; user: AuthUser };
export type Me = AuthUser & {
  serverToday: string;
  telegramLinked?: boolean;
  notificationMutedTypes?: string[];
  criticalNotificationTypes?: string[];
};
export type TelegramLinkResponse = {
  deepLink: string;
  expiresAt: string;
};
export type Preferences = { language?: string; calendarPref?: string };
export type User = Omit<AuthUser, 'permissions'> & { phone?: string | null; isActive: boolean };
export type CreateUser = { userName: string; name: string; role: Role; floor: number; password: string; phone?: string | null };
export type UpdateUser = Partial<Omit<CreateUser, 'userName' | 'password'>> & { isActive?: boolean };
export type UsersPage = { items: User[]; total: number };

export const clientTypes = ['individual', 'company'] as const;
export type ClientType = typeof clientTypes[number];

export type Client = {
  id: string;
  name: string;
  type: ClientType;
  contactPerson?: string | null;
  phones: string[];
  telegram?: string | null;
  whatsApp?: string | null;
  email?: string | null;
  address?: string | null;
  tin?: string | null;
  creditLimit?: number | null;
  notes?: string | null;
  createdAt: string;
};

export type ClientOrderSummary = {
  id: string;
  orderNo: string;
  title: string;
  status: string;
  deadline: string;
};

export type ClientDetail = Client & {
  orders: ClientOrderSummary[];
  totalBilled?: number | null;
  totalPaid?: number | null;
  outstanding?: number | null;
  creditExposure?: number | null;
};

export type CreateClient = {
  name: string;
  type: ClientType;
  phones: string[];
  contactPerson?: string | null;
  telegram?: string | null;
  whatsApp?: string | null;
  email?: string | null;
  address?: string | null;
  tin?: string | null;
  creditLimit?: number | null;
  notes?: string | null;
};

export type UpdateClient = CreateClient;
export type ClientsPage = { items: Client[]; total: number };

export type DuplicateClientMatch = {
  id: string;
  name: string;
  matchedOn: string;
};

export type CheckDuplicateClientResult = {
  duplicates: DuplicateClientMatch[];
};

export const itemCategories = ['Paper', 'Ink', 'Plate', 'Fabric', 'Thread', 'Packaging', 'Other'] as const;

export type Location = {
  id: string;
  code: string;
  nameEn: string;
  nameAm: string;
  floor: number;
};

export type ItemLocation = {
  locationId: string;
  locationCode: string;
  locationNameEn: string;
  locationNameAm: string;
  floor: number;
  reorderLevel: number;
  onHand: number;
  reserved: number;
};

export type ItemLocationInput = {
  locationCode: string;
  reorderLevel: number;
};

export type Item = {
  id: string;
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost?: number;
  active: boolean;
  locations: ItemLocation[];
};

export type CreateItem = {
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost?: number;
  active?: boolean;
  locations?: ItemLocationInput[];
};

export type UpdateItem = {
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost: number;
  active: boolean;
};

export type ItemsPage = { items: Item[]; total: number };

export type Supplier = {
  id: string;
  name: string;
  phone?: string | null;
  itemsNote?: string | null;
};

export type CreateSupplier = {
  name: string;
  phone?: string | null;
  itemsNote?: string | null;
};

export type SuppliersPage = { items: Supplier[]; total: number };

export const orderStatuses = [
  'pendingReview',
  'designInProgress',
  'proofUploaded',
  'awaitingDesignApproval',
  'designApproved',
  'sampleInProduction',
  'sampleReady',
  'awaitingSampleApproval',
  'sampleApproved',
  'massProductionActive',
  'productionCompleted',
  'readyForDelivery',
  'deliveredAndClosed',
  'onHold',
  'cancelled',
] as const;

export type OrderStatus = typeof orderStatuses[number];

export const orderCategories = ['printing', 'garment', 'mixed'] as const;
export type OrderCategory = typeof orderCategories[number];

export const orderLineKinds = ['print', 'garment', 'service'] as const;
export type OrderLineKind = typeof orderLineKinds[number];

export const materialStatuses = [
  'notDefined',
  'external',
  'awaitingClientMaterial',
  'shortage',
  'ready',
] as const;
export type MaterialStatus = typeof materialStatuses[number];

export const paymentTermsList = ['fullUpfront', 'deposit', 'onDelivery', 'credit'] as const;
export type PaymentTerms = typeof paymentTermsList[number];

export const depositGates = ['beforeDesign', 'beforeProduction'] as const;
export type DepositGate = typeof depositGates[number];

export const paymentStatuses = [
  'unpaid',
  'partial',
  'paid',
  'creditAuthorized',
  'overdue',
  'refundDue',
] as const;
export type PaymentStatus = typeof paymentStatuses[number];

export const orderPriorities = ['low', 'normal', 'high', 'urgent'] as const;
export type OrderPriority = typeof orderPriorities[number];

export const shareChannels = ['telegram', 'whatsApp', 'flashDrive', 'inPerson', 'email'] as const;
export type ShareChannel = typeof shareChannels[number];

export const clientDecisions = ['approved', 'changesRequested', 'rejected'] as const;
export type ClientDecision = typeof clientDecisions[number];

export const designRejectOutcomes = ['hold', 'cancel'] as const;
export type DesignRejectOutcome = typeof designRejectOutcomes[number];

export type ApprovalGate = 'design' | 'sample';
export type DesignQueueFilter = 'me' | 'unassigned' | 'all';

export type StoredFile = {
  id: string;
  name: string;
  mime: string;
  size: number;
  hasThumbnail: boolean;
};

export type Proof = {
  id: string;
  version: number;
  uploadedBy: string;
  uploadedByName: string;
  files: StoredFile[];
  isApproved: boolean;
  createdAt: string;
};

export type ApprovalLog = {
  id: string;
  gate: ApprovalGate;
  proofId: string | null;
  sharedChannel: ShareChannel | null;
  sharedAt: string | null;
  decision: ClientDecision | null;
  clientContact: string | null;
  notes: string | null;
  evidenceFileId: string | null;
  evidenceFile: StoredFile | null;
  userId: string;
  actorName: string;
  at: string;
};

export type DesignQueueItem = {
  id: string;
  orderNo: string;
  title: string;
  clientName: string;
  category: OrderCategory;
  deadline: string;
  priority: OrderPriority;
  designRevisions: number;
  latestRevisionNotes: string | null;
  assignedDesignerId: string | null;
  assignedDesignerName: string | null;
};

export const garmentSizes = ['XS', 'S', 'M', 'L', 'XL', 'XXL'] as const;

export type OrderLineInput = {
  kind: OrderLineKind;
  description: string;
  quantity: number;
  unit: string;
  unitPrice: number;
  sizeBreakdown?: Record<string, number> | null;
};

export type OrderLine = {
  id: string;
  lineNo: number;
  kind: OrderLineKind;
  description: string;
  quantity: number;
  unit: string;
  sizeBreakdown: Record<string, number> | null;
  unitPrice?: number;
  lineTotal?: number;
  deliveredQty?: number;
};

export type DeliveryLineInput = {
  orderLineId: string;
  quantity: number;
};

export type DeliveryLineDto = {
  id: string;
  orderLineId: string;
  lineNo: number;
  description: string;
  quantity: number;
  unit: string;
};

export type DeliveryDto = {
  id: string;
  orderId: string;
  receiverName: string;
  receiverPhone: string;
  deliveredAt: string;
  photoId?: string | null;
  photo?: StoredFile | null;
  notes?: string | null;
  recordedByUserId: string;
  recordedByName: string;
  createdAt: string;
  lines: DeliveryLineDto[];
};

export type OrderStatusHistory = {
  id: string;
  fromStatus: OrderStatus | null;
  toStatus: OrderStatus;
  action: string;
  userId: string;
  actorName: string;
  note: string | null;
  at: string;
};

export type BlockedAction = {
  action: string;
  code: string;
};

export type OrderSpecifications = {
  description?: string | null;
  attachmentIds?: string[] | null;
};

export type Order = {
  id: string;
  orderNo: string;
  clientId: string;
  clientName: string;
  category: OrderCategory;
  title: string;
  deadline: string;
  priority: OrderPriority;
  status: OrderStatus;
  previousStatus: OrderStatus | null;
  materialStatus: MaterialStatus;
  paymentTerms: PaymentTerms;
  depositPercent: number;
  depositGate: DepositGate;
  paymentStatus: PaymentStatus;
  sampleRequired: boolean;
  isOverdue: boolean;
  subtotal?: number;
  discount?: number;
  totalAmount?: number;
  rowVersion: number;
  createdAt: string;
};

export type LinkedOrderSummary = {
  id: string;
  orderNo: string;
  title: string;
  category: OrderCategory;
  status: OrderStatus;
};

export type OrderDetail = Order & {
  specifications: OrderSpecifications;
  designRevisions: number;
  sampleRevisions: number;
  assignedDesignerId: string | null;
  assignedDesignerName: string | null;
  lines: OrderLine[];
  history: OrderStatusHistory[];
  proofs: Proof[];
  approvalLogs: ApprovalLog[];
  allowedActions: string[];
  blockedActions: BlockedAction[];
  sampleTickets?: import('./tickets').TicketSummaryDto[] | null;
  deliveries?: DeliveryDto[] | null;
  linkedOrders?: LinkedOrderSummary[] | null;
};

export type CreateOrder = {
  clientId: string;
  title: string;
  specifications?: OrderSpecifications | null;
  deadline: string;
  priority: OrderPriority;
  paymentTerms: PaymentTerms;
  depositPercent: number;
  depositGate: DepositGate;
  sampleRequired: boolean;
  discount: number;
  lines: OrderLineInput[];
};

export type UpdateOrder = CreateOrder & {
  rowVersion?: number;
};

export type OrderActionRequest = {
  reason?: string | null;
  designerId?: string | null;
  fileIds?: string[] | null;
  channel?: ShareChannel | null;
  decision?: ClientDecision | null;
  scope?: import('./tickets').SampleChangeScope | null;
  lineIds?: string[] | null;
  clientContact?: string | null;
  notes?: string | null;
  evidenceFileId?: string | null;
  outcome?: DesignRejectOutcome | null;
  lines?: DeliveryLineInput[] | null;
  receiverName?: string | null;
  receiverPhone?: string | null;
  deliveredAt?: string | null;
  photoId?: string | null;
  rowVersion?: number;
};

export type OrdersPage = { items: Order[]; total: number };

export const invoiceTypes = ['deposit', 'final'] as const;
export type InvoiceType = typeof invoiceTypes[number];

export const paymentMethods = ['cash', 'bankTransfer', 'cheque'] as const;
export type PaymentMethod = typeof paymentMethods[number];

export const chequeStatuses = ['received', 'deposited', 'cleared', 'bounced'] as const;
export type ChequeStatus = typeof chequeStatuses[number];

export const refundDecisionTypes = ['refund', 'retain'] as const;
export type RefundDecisionType = typeof refundDecisionTypes[number];

export type InvoiceDto = {
  id: string;
  orderId: string;
  type: InvoiceType;
  amount: number;
  vatAmount: number;
  withholdingAmount: number;
  fiscalReceiptNo: string;
  createdByUserId: string;
  createdByName: string;
  createdAt: string;
};

export type ChequeEventDto = {
  id: string;
  paymentId: string;
  status: ChequeStatus;
  reason?: string | null;
  recordedByUserId: string;
  recordedByName: string;
  recordedAt: string;
};

export type PaymentDto = {
  id: string;
  orderId: string;
  amount: number;
  method: PaymentMethod;
  reference: string;
  bankName?: string | null;
  chequeNo?: string | null;
  receivedAt: string;
  attachmentId?: string | null;
  reversalOfPaymentId?: string | null;
  reason?: string | null;
  recordedByUserId: string;
  recordedByName: string;
  createdAt: string;
  currentChequeStatus?: ChequeStatus | null;
  chequeEvents: ChequeEventDto[];
};

export type CreditAuthorizationDto = {
  id: string;
  orderId: string;
  amount: number;
  dueDate: string;
  note?: string | null;
  authorizedByUserId: string;
  authorizedByName: string;
  authorizedAt: string;
};

export type RefundDecisionDto = {
  id: string;
  orderId: string;
  decision: RefundDecisionType;
  reason: string;
  refundPaymentId?: string | null;
  decidedByUserId: string;
  decidedByName: string;
  decidedAt: string;
};

export type OrderBillingDto = {
  orderId: string;
  orderTotal: number;
  paid: number;
  pending: number;
  balance: number;
  collectable: number;
  paymentStatus: PaymentStatus;
  invoices: InvoiceDto[];
  payments: PaymentDto[];
  credit?: CreditAuthorizationDto | null;
  refundDecision?: RefundDecisionDto | null;
};

export type ReceivableItemDto = {
  orderId: string;
  orderNo: string;
  clientId: string;
  clientName: string;
  orderStatus: OrderStatus;
  paymentStatus: PaymentStatus;
  creditAmount: number;
  balance: number;
  dueDate: string;
  isOverdue: boolean;
};
