class CommentAuthor {
  const CommentAuthor({
    required this.userId,
    required this.fullName,
    required this.userType,
    this.avatarUrl,
  });

  final String userId;
  final String fullName;
  final String userType;
  final String? avatarUrl;

  factory CommentAuthor.fromJson(Map<String, dynamic> json) => CommentAuthor(
    userId: (json['userId'] ?? '').toString(),
    fullName: (json['fullName'] ?? 'Community member').toString(),
    userType: (json['userType'] ?? '').toString(),
    avatarUrl: json['avatarUrl']?.toString(),
  );
}

class MapComment {
  const MapComment({
    required this.id,
    required this.targetType,
    required this.targetId,
    required this.content,
    required this.author,
    required this.createdAt,
    required this.updatedAt,
    required this.canDelete,
    required this.canReport,
    this.parentCommentId,
    this.cooldownSeconds,
    this.status = 'published',
  });

  final String id;
  final String targetType;
  final String targetId;
  final String? parentCommentId;
  final String content;
  final CommentAuthor author;
  final DateTime createdAt;
  final DateTime updatedAt;
  final bool canDelete;
  final bool canReport;
  final int? cooldownSeconds;
  final String status;

  factory MapComment.fromJson(Map<String, dynamic> json) => MapComment(
    id: (json['commentId'] ?? '').toString(),
    targetType: (json['targetType'] ?? '').toString(),
    targetId: (json['targetId'] ?? '').toString(),
    parentCommentId: json['parentCommentId']?.toString(),
    content: (json['content'] ?? '').toString(),
    author: CommentAuthor.fromJson(
      Map<String, dynamic>.from(json['author'] as Map? ?? const {}),
    ),
    createdAt: DateTime.parse(json['createdAt'].toString()),
    updatedAt: DateTime.parse(json['updatedAt'].toString()),
    canDelete: json['canDelete'] == true,
    canReport: json['canReport'] == true,
    cooldownSeconds: (json['cooldownSeconds'] as num?)?.toInt(),
    status: (json['status'] ?? 'published').toString(),
  );
}

class CommentPage {
  const CommentPage({
    required this.items,
    required this.totalCount,
    required this.page,
    required this.pageSize,
    required this.totalPages,
    required this.sort,
  });

  final List<MapComment> items;
  final int totalCount;
  final int page;
  final int pageSize;
  final int totalPages;
  final String sort;

  factory CommentPage.fromJson(Map<String, dynamic> json) => CommentPage(
    items: (json['items'] as List? ?? const [])
        .map(
          (item) => MapComment.fromJson(Map<String, dynamic>.from(item as Map)),
        )
        .toList(growable: false),
    totalCount: (json['totalCount'] as num?)?.toInt() ?? 0,
    page: (json['page'] as num?)?.toInt() ?? 1,
    pageSize: (json['pageSize'] as num?)?.toInt() ?? 10,
    totalPages: (json['totalPages'] as num?)?.toInt() ?? 0,
    sort: (json['sort'] ?? 'newest').toString(),
  );
}

class CommentTarget {
  const CommentTarget(this.type, this.id);

  final String type;
  final String id;

  String get key => '${type.toLowerCase()}:${id.toLowerCase()}';
}

class CommentRealtimeChange {
  const CommentRealtimeChange({
    required this.eventId,
    required this.targetType,
    required this.targetId,
    required this.commentId,
  });

  final String eventId;
  final String targetType;
  final String targetId;
  final String commentId;

  factory CommentRealtimeChange.fromJson(Map<String, dynamic> json) =>
      CommentRealtimeChange(
        eventId: (json['eventId'] ?? '').toString(),
        targetType: (json['targetType'] ?? '').toString(),
        targetId: (json['targetId'] ?? '').toString(),
        commentId: (json['commentId'] ?? '').toString(),
      );
}
