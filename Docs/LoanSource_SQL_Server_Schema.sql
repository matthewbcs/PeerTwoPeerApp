/*
 LoanSource - SQL Server domain schema
 IMPORTANT:
 1. Configure ASP.NET Core Identity using ApplicationUser : IdentityUser.
 2. Run the EF Core Identity migration first. This script requires dbo.AspNetUsers.
 3. Run this script once against the same SQL Server database.
 4. Do not store passwords, raw card details or online-banking credentials here.
    Store payment-provider references/tokens only.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.BorrowerProfiles (
    UserId NVARCHAR(450) NOT NULL PRIMARY KEY,
    JobTitle NVARCHAR(120) NULL,
    EmploymentStatus NVARCHAR(40) NULL,
    AnnualIncome DECIMAL(18,2) NULL,
    MonthlyIncome DECIMAL(18,2) NULL,
    MonthlyExpenditure DECIMAL(18,2) NULL,
    AddressLine1 NVARCHAR(150) NULL,
    AddressLine2 NVARCHAR(150) NULL,
    TownCity NVARCHAR(100) NULL,
    Postcode NVARCHAR(20) NULL,
    CountryCode CHAR(2) NOT NULL DEFAULT 'GB',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_BorrowerProfiles_User FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id)
);

CREATE TABLE dbo.InvestorProfiles (
    UserId NVARCHAR(450) NOT NULL PRIMARY KEY,
    DisplayName NVARCHAR(100) NULL,
    VerificationStatus NVARCHAR(30) NOT NULL DEFAULT 'Pending',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_InvestorProfiles_User FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_InvestorProfiles_Verification CHECK (VerificationStatus IN ('Pending','InReview','Verified','Rejected','Suspended'))
);

-- Provider references only; no raw bank/card credentials.
CREATE TABLE dbo.PaymentAccounts (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    UserId NVARCHAR(450) NOT NULL,
    Provider NVARCHAR(40) NOT NULL,
    ProviderAccountReference NVARCHAR(200) NOT NULL,
    AccountPurpose NVARCHAR(20) NOT NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Pending',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_PaymentAccounts_User FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT UQ_PaymentAccounts_ProviderRef UNIQUE (Provider, ProviderAccountReference),
    CONSTRAINT CK_PaymentAccounts_Purpose CHECK (AccountPurpose IN ('Payout','Collection','Both'))
);
CREATE INDEX IX_PaymentAccounts_User ON dbo.PaymentAccounts(UserId);

CREATE TABLE dbo.LoanRequests (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    BorrowerId NVARCHAR(450) NOT NULL,
    AmountRequested DECIMAL(18,2) NOT NULL,
    Purpose NVARCHAR(1000) NOT NULL,
    RequestedTermMonths SMALLINT NOT NULL,
    AdditionalInformation NVARCHAR(2000) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Draft',
    ViewCount INT NOT NULL DEFAULT 0,
    SubmittedAtUtc DATETIME2(3) NULL,
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc DATETIME2(3) NULL,
    RowVersion ROWVERSION,
    CONSTRAINT FK_LoanRequests_Borrower FOREIGN KEY (BorrowerId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LoanRequests_Amount CHECK (AmountRequested BETWEEN 50 AND 3000),
    CONSTRAINT CK_LoanRequests_Term CHECK (RequestedTermMonths BETWEEN 1 AND 120),
    CONSTRAINT CK_LoanRequests_Status CHECK (Status IN ('Draft','Open','OfferAccepted','Funded','Withdrawn','Expired','Declined'))
);
CREATE INDEX IX_LoanRequests_Status_Submitted ON dbo.LoanRequests(Status, SubmittedAtUtc);
CREATE INDEX IX_LoanRequests_Borrower_Created ON dbo.LoanRequests(BorrowerId, CreatedAtUtc DESC);

CREATE TABLE dbo.LoanOffers (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanRequestId UNIQUEIDENTIFIER NOT NULL,
    InvestorId NVARCHAR(450) NOT NULL,
    ProposedPrincipal DECIMAL(18,2) NOT NULL,
    AnnualInterestRate DECIMAL(7,4) NOT NULL,
    TermMonths SMALLINT NOT NULL,
    ProposedInstalment DECIMAL(18,2) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Pending',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc DATETIME2(3) NULL,
    RowVersion ROWVERSION,
    CONSTRAINT FK_LoanOffers_Request FOREIGN KEY (LoanRequestId) REFERENCES dbo.LoanRequests(Id),
    CONSTRAINT FK_LoanOffers_Investor FOREIGN KEY (InvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LoanOffers_Principal CHECK (ProposedPrincipal > 0 AND ProposedPrincipal <= 3000),
    CONSTRAINT CK_LoanOffers_Rate CHECK (AnnualInterestRate BETWEEN 0 AND 100),
    CONSTRAINT CK_LoanOffers_Term CHECK (TermMonths BETWEEN 1 AND 120),
    CONSTRAINT CK_LoanOffers_Status CHECK (Status IN ('Pending','Negotiating','Accepted','Rejected','Withdrawn','Expired'))
);
CREATE INDEX IX_LoanOffers_Request_Status ON dbo.LoanOffers(LoanRequestId, Status);
CREATE INDEX IX_LoanOffers_Investor_Created ON dbo.LoanOffers(InvestorId, CreatedAtUtc DESC);

CREATE TABLE dbo.OfferRevisions (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanOfferId UNIQUEIDENTIFIER NOT NULL,
    ProposedByUserId NVARCHAR(450) NOT NULL,
    ProposedPrincipal DECIMAL(18,2) NOT NULL,
    AnnualInterestRate DECIMAL(7,4) NOT NULL,
    TermMonths SMALLINT NOT NULL,
    ProposedInstalment DECIMAL(18,2) NULL,
    Note NVARCHAR(1000) NULL,
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_OfferRevisions_Offer FOREIGN KEY (LoanOfferId) REFERENCES dbo.LoanOffers(Id),
    CONSTRAINT FK_OfferRevisions_User FOREIGN KEY (ProposedByUserId) REFERENCES dbo.AspNetUsers(Id)
);
CREATE INDEX IX_OfferRevisions_Offer ON dbo.OfferRevisions(LoanOfferId, CreatedAtUtc);

CREATE TABLE dbo.Messages (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanRequestId UNIQUEIDENTIFIER NULL,
    LoanOfferId UNIQUEIDENTIFIER NULL,
    SenderId NVARCHAR(450) NOT NULL,
    MessageText NVARCHAR(4000) NOT NULL,
    SentAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    ReadAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_Messages_Request FOREIGN KEY (LoanRequestId) REFERENCES dbo.LoanRequests(Id),
    CONSTRAINT FK_Messages_Offer FOREIGN KEY (LoanOfferId) REFERENCES dbo.LoanOffers(Id),
    CONSTRAINT FK_Messages_Sender FOREIGN KEY (SenderId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_Messages_Context CHECK (LoanRequestId IS NOT NULL OR LoanOfferId IS NOT NULL)
);
CREATE INDEX IX_Messages_Offer_Sent ON dbo.Messages(LoanOfferId, SentAtUtc);

CREATE TABLE dbo.BorrowerConsents (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    BorrowerId NVARCHAR(450) NOT NULL,
    ConsentType NVARCHAR(50) NOT NULL,
    Purpose NVARCHAR(500) NOT NULL,
    ConsentVersion NVARCHAR(30) NOT NULL,
    Granted BIT NOT NULL,
    GrantedAtUtc DATETIME2(3) NULL,
    WithdrawnAtUtc DATETIME2(3) NULL,
    RecordedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_BorrowerConsents_User FOREIGN KEY (BorrowerId) REFERENCES dbo.AspNetUsers(Id)
);
CREATE INDEX IX_BorrowerConsents_User_Type ON dbo.BorrowerConsents(BorrowerId, ConsentType, RecordedAtUtc DESC);

CREATE TABLE dbo.CreditChecks (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanRequestId UNIQUEIDENTIFIER NOT NULL,
    LoanOfferId UNIQUEIDENTIFIER NULL,
    BorrowerId NVARCHAR(450) NOT NULL,
    RequestedByInvestorId NVARCHAR(450) NOT NULL,
    ConsentId UNIQUEIDENTIFIER NOT NULL,
    Provider NVARCHAR(60) NOT NULL,
    ProviderReference NVARCHAR(200) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Requested',
    Cost DECIMAL(10,2) NOT NULL DEFAULT 4.00,
    Currency CHAR(3) NOT NULL DEFAULT 'GBP',
    ResultReference NVARCHAR(500) NULL,
    RequestedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_CreditChecks_Request FOREIGN KEY (LoanRequestId) REFERENCES dbo.LoanRequests(Id),
    CONSTRAINT FK_CreditChecks_Offer FOREIGN KEY (LoanOfferId) REFERENCES dbo.LoanOffers(Id),
    CONSTRAINT FK_CreditChecks_Borrower FOREIGN KEY (BorrowerId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_CreditChecks_Investor FOREIGN KEY (RequestedByInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_CreditChecks_Consent FOREIGN KEY (ConsentId) REFERENCES dbo.BorrowerConsents(Id),
    CONSTRAINT CK_CreditChecks_Status CHECK (Status IN ('Requested','InProgress','Completed','Failed','Cancelled'))
);

CREATE TABLE dbo.LoanAgreements (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanOfferId UNIQUEIDENTIFIER NOT NULL UNIQUE,
    BorrowerId NVARCHAR(450) NOT NULL,
    OriginalInvestorId NVARCHAR(450) NOT NULL,
    GrossPrincipal DECIMAL(18,2) NOT NULL,
    ArrangementFee DECIMAL(18,2) NOT NULL,
    NetPayout DECIMAL(18,2) NOT NULL,
    AnnualInterestRate DECIMAL(7,4) NOT NULL,
    TermMonths SMALLINT NOT NULL,
    TotalRepayable DECIMAL(18,2) NOT NULL,
    Currency CHAR(3) NOT NULL DEFAULT 'GBP',
    AgreementVersion NVARCHAR(30) NOT NULL,
    AgreementDocumentReference NVARCHAR(500) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'AwaitingSignatures',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    FullySignedAtUtc DATETIME2(3) NULL,
    ActivatedAtUtc DATETIME2(3) NULL,
    RowVersion ROWVERSION,
    CONSTRAINT FK_LoanAgreements_Offer FOREIGN KEY (LoanOfferId) REFERENCES dbo.LoanOffers(Id),
    CONSTRAINT FK_LoanAgreements_Borrower FOREIGN KEY (BorrowerId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_LoanAgreements_Investor FOREIGN KEY (OriginalInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LoanAgreements_Amounts CHECK (GrossPrincipal > 0 AND ArrangementFee >= 0 AND NetPayout >= 0 AND TotalRepayable >= NetPayout),
    CONSTRAINT CK_LoanAgreements_Status CHECK (Status IN ('AwaitingSignatures','Signed','FundingPending','Active','Completed','Cancelled','Defaulted'))
);
CREATE INDEX IX_LoanAgreements_Borrower_Status ON dbo.LoanAgreements(BorrowerId, Status);
CREATE INDEX IX_LoanAgreements_Investor_Status ON dbo.LoanAgreements(OriginalInvestorId, Status);

CREATE TABLE dbo.AgreementSignatures (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanAgreementId UNIQUEIDENTIFIER NOT NULL,
    SignerUserId NVARCHAR(450) NOT NULL,
    SignerRole NVARCHAR(20) NOT NULL,
    Provider NVARCHAR(60) NOT NULL,
    ProviderEnvelopeReference NVARCHAR(200) NULL,
    SignedAtUtc DATETIME2(3) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Pending',
    EvidenceReference NVARCHAR(500) NULL,
    CONSTRAINT FK_AgreementSignatures_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id),
    CONSTRAINT FK_AgreementSignatures_User FOREIGN KEY (SignerUserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_AgreementSignatures_Role CHECK (SignerRole IN ('Borrower','Investor')),
    CONSTRAINT UQ_AgreementSignatures_AgreementRole UNIQUE (LoanAgreementId, SignerRole)
);

-- Ownership history supports investor-to-investor loan transfers.
CREATE TABLE dbo.LoanOwnership (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanAgreementId UNIQUEIDENTIFIER NOT NULL,
    InvestorId NVARCHAR(450) NOT NULL,
    AcquiredAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    ReleasedAtUtc DATETIME2(3) NULL,
    AcquisitionType NVARCHAR(30) NOT NULL,
    CONSTRAINT FK_LoanOwnership_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id),
    CONSTRAINT FK_LoanOwnership_Investor FOREIGN KEY (InvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LoanOwnership_Type CHECK (AcquisitionType IN ('InitialFunding','Trade','Transfer'))
);
CREATE UNIQUE INDEX UX_LoanOwnership_CurrentOwner ON dbo.LoanOwnership(LoanAgreementId) WHERE ReleasedAtUtc IS NULL;
CREATE INDEX IX_LoanOwnership_Investor ON dbo.LoanOwnership(InvestorId, ReleasedAtUtc);

CREATE TABLE dbo.LoanRepayments (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanAgreementId UNIQUEIDENTIFIER NOT NULL,
    InstalmentNumber SMALLINT NOT NULL,
    DueDate DATE NOT NULL,
    PrincipalDue DECIMAL(18,2) NOT NULL,
    InterestDue DECIMAL(18,2) NOT NULL,
    TotalDue AS (PrincipalDue + InterestDue) PERSISTED,
    AmountPaid DECIMAL(18,2) NOT NULL DEFAULT 0,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Pending',
    PaidAtUtc DATETIME2(3) NULL,
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_LoanRepayments_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id),
    CONSTRAINT UQ_LoanRepayments_Instalment UNIQUE (LoanAgreementId, InstalmentNumber),
    CONSTRAINT CK_LoanRepayments_Amounts CHECK (PrincipalDue >= 0 AND InterestDue >= 0 AND AmountPaid >= 0),
    CONSTRAINT CK_LoanRepayments_Status CHECK (Status IN ('Pending','Processing','PartPaid','Paid','Overdue','Failed','Waived'))
);
CREATE INDEX IX_LoanRepayments_Due_Status ON dbo.LoanRepayments(Status, DueDate);

CREATE TABLE dbo.PaymentTransactions (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanAgreementId UNIQUEIDENTIFIER NULL,
    LoanRepaymentId UNIQUEIDENTIFIER NULL,
    PayerUserId NVARCHAR(450) NULL,
    PayeeUserId NVARCHAR(450) NULL,
    Provider NVARCHAR(40) NOT NULL,
    ProviderTransactionReference NVARCHAR(200) NULL,
    TransactionType NVARCHAR(30) NOT NULL,
    Status NVARCHAR(30) NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    PlatformFee DECIMAL(18,2) NOT NULL DEFAULT 0,
    Currency CHAR(3) NOT NULL DEFAULT 'GBP',
    IdempotencyKey NVARCHAR(100) NOT NULL UNIQUE,
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAtUtc DATETIME2(3) NULL,
    FailureCode NVARCHAR(100) NULL,
    FailureMessage NVARCHAR(500) NULL,
    CONSTRAINT FK_PaymentTransactions_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id),
    CONSTRAINT FK_PaymentTransactions_Repayment FOREIGN KEY (LoanRepaymentId) REFERENCES dbo.LoanRepayments(Id),
    CONSTRAINT FK_PaymentTransactions_Payer FOREIGN KEY (PayerUserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_PaymentTransactions_Payee FOREIGN KEY (PayeeUserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_PaymentTransactions_Amounts CHECK (Amount >= 0 AND PlatformFee >= 0),
    CONSTRAINT CK_PaymentTransactions_Type CHECK (TransactionType IN ('LoanPayout','Repayment','CreditCheckFee','LoanTrade','LLGTrade','Refund','Adjustment'))
);
CREATE INDEX IX_PaymentTransactions_Agreement ON dbo.PaymentTransactions(LoanAgreementId, CreatedAtUtc DESC);

CREATE TABLE dbo.UserRatings (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    BorrowerId NVARCHAR(450) NOT NULL,
    Rating NVARCHAR(2) NOT NULL,
    Score DECIMAL(9,4) NULL,
    CalculationVersion NVARCHAR(30) NOT NULL,
    Explanation NVARCHAR(1000) NULL,
    CalculatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_UserRatings_Borrower FOREIGN KEY (BorrowerId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_UserRatings_Rating CHECK (Rating IN ('A+','A','B','C','D'))
);
CREATE INDEX IX_UserRatings_Borrower_Date ON dbo.UserRatings(BorrowerId, CalculatedAtUtc DESC);

CREATE TABLE dbo.LoanTrades (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LoanAgreementId UNIQUEIDENTIFIER NOT NULL,
    SellerInvestorId NVARCHAR(450) NOT NULL,
    BuyerInvestorId NVARCHAR(450) NOT NULL,
    RemainingBalanceAtOffer DECIMAL(18,2) NOT NULL,
    ProposedSalePrice DECIMAL(18,2) NOT NULL,
    PlatformFee DECIMAL(18,2) NOT NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Proposed',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_LoanTrades_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id),
    CONSTRAINT FK_LoanTrades_Seller FOREIGN KEY (SellerInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_LoanTrades_Buyer FOREIGN KEY (BuyerInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LoanTrades_Parties CHECK (SellerInvestorId <> BuyerInvestorId),
    CONSTRAINT CK_LoanTrades_Amounts CHECK (RemainingBalanceAtOffer >= 0 AND ProposedSalePrice >= 0 AND PlatformFee >= 0),
    CONSTRAINT CK_LoanTrades_Status CHECK (Status IN ('Proposed','Accepted','Rejected','Cancelled','Completed','Expired'))
);
CREATE INDEX IX_LoanTrades_Agreement_Status ON dbo.LoanTrades(LoanAgreementId, Status);

CREATE TABLE dbo.LLGs (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    OwnerInvestorId NVARCHAR(450) NOT NULL,
    GroupName NVARCHAR(120) NOT NULL,
    Description NVARCHAR(1000) NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Draft',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_LLGs_Owner FOREIGN KEY (OwnerInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LLGs_Status CHECK (Status IN ('Draft','AvailableForSale','InTrade','Sold','Archived'))
);
CREATE INDEX IX_LLGs_Owner_Status ON dbo.LLGs(OwnerInvestorId, Status);

CREATE TABLE dbo.LLGLoans (
    LLGId UNIQUEIDENTIFIER NOT NULL,
    LoanAgreementId UNIQUEIDENTIFIER NOT NULL,
    AddedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_LLGLoans PRIMARY KEY (LLGId, LoanAgreementId),
    CONSTRAINT FK_LLGLoans_LLG FOREIGN KEY (LLGId) REFERENCES dbo.LLGs(Id),
    CONSTRAINT FK_LLGLoans_Agreement FOREIGN KEY (LoanAgreementId) REFERENCES dbo.LoanAgreements(Id)
);

CREATE TABLE dbo.LLGTrades (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    LLGId UNIQUEIDENTIFIER NOT NULL,
    SellerInvestorId NVARCHAR(450) NOT NULL,
    BuyerInvestorId NVARCHAR(450) NOT NULL,
    RemainingBalanceAtOffer DECIMAL(18,2) NOT NULL,
    ProposedSalePrice DECIMAL(18,2) NOT NULL,
    PlatformFee DECIMAL(18,2) NOT NULL,
    Status NVARCHAR(30) NOT NULL DEFAULT 'Proposed',
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_LLGTrades_LLG FOREIGN KEY (LLGId) REFERENCES dbo.LLGs(Id),
    CONSTRAINT FK_LLGTrades_Seller FOREIGN KEY (SellerInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT FK_LLGTrades_Buyer FOREIGN KEY (BuyerInvestorId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_LLGTrades_Parties CHECK (SellerInvestorId <> BuyerInvestorId),
    CONSTRAINT CK_LLGTrades_Amounts CHECK (RemainingBalanceAtOffer >= 0 AND ProposedSalePrice >= 0 AND PlatformFee >= 0),
    CONSTRAINT CK_LLGTrades_Status CHECK (Status IN ('Proposed','Accepted','Rejected','Cancelled','Completed','Expired'))
);

CREATE TABLE dbo.AuditEvents (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ActorUserId NVARCHAR(450) NULL,
    EventType NVARCHAR(100) NOT NULL,
    EntityType NVARCHAR(100) NOT NULL,
    EntityId NVARCHAR(100) NOT NULL,
    CorrelationId NVARCHAR(100) NULL,
    DetailsJson NVARCHAR(MAX) NULL,
    OccurredAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_AuditEvents_Actor FOREIGN KEY (ActorUserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_AuditEvents_Json CHECK (DetailsJson IS NULL OR ISJSON(DetailsJson) = 1)
);
CREATE INDEX IX_AuditEvents_Entity ON dbo.AuditEvents(EntityType, EntityId, OccurredAtUtc DESC);

CREATE TABLE dbo.NotificationLogs (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    UserId NVARCHAR(450) NOT NULL,
    Channel NVARCHAR(20) NOT NULL,
    TemplateKey NVARCHAR(100) NOT NULL,
    RelatedEntityType NVARCHAR(60) NULL,
    RelatedEntityId NVARCHAR(100) NULL,
    Status NVARCHAR(30) NOT NULL,
    ProviderReference NVARCHAR(200) NULL,
    CreatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    SentAtUtc DATETIME2(3) NULL,
    CONSTRAINT FK_NotificationLogs_User FOREIGN KEY (UserId) REFERENCES dbo.AspNetUsers(Id),
    CONSTRAINT CK_NotificationLogs_Channel CHECK (Channel IN ('Email','SMS','InApp'))
);
CREATE INDEX IX_NotificationLogs_User_Date ON dbo.NotificationLogs(UserId, CreatedAtUtc DESC);

COMMIT TRANSACTION;
