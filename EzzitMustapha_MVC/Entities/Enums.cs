namespace EzzitMustapha_MVC.Entities.Enums;

public enum AlertCategory { BadParking, LightsOn, WindowOpen, Damage, TowingRisk, TheftSuspicion, Other }
public enum AlertUrgency { Low, Medium, High, Critical }
public enum AlertStatus { New, Seen, Acknowledged, Resolved, Spam, Blocked }
public enum ConversationType { AlertAnonymous, Private, Listing }   // Listing : acheteur ↔ vendeur (marketplace)
public enum NotificationType { NewAlert, NewMessage, AlertResolved, PostComment, PostLike, System, ModerationDecision, VehicleVerification }
public enum NotificationChannel { InApp, Sms, Email }
public enum ReportReason { Spam, Harassment, Inappropriate, Fraud, Other }
public enum ReportStatus { Open, Reviewed, Actioned, Dismissed }
public enum ReportTargetType { Alert, Post, Comment, Message, User, Listing }
public enum ModerationStatus { Visible, Flagged, Hidden, Removed }
public enum UserRole { User, Moderator, Admin }
public enum PostCategory { Tips, Traffic, Help, News, Other }
public enum ListingCategory { Parts, Accessories, Services, Vehicles, Other }
public enum ListingCondition { New, Used }
public enum ListingStatus { Active, Sold }   // « expirée » se calcule à la lecture (ExpiresAt), pas de tâche de fond
public enum VerificationStatus { NotSubmitted, Pending, Verified, Rejected }
public enum DocumentType { RegistrationCard, Insurance, PurchaseInvoice, Other }
