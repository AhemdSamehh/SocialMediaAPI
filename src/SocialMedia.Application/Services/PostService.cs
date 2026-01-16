using System;
using System.Security.Claims;
using EducationCenter.Core.RepositoryContracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Serilog;
using SocialMedia.Application.Dtos;
using SocialMedia.Application.ServiceContracts;
using SocialMedia.Core.Entities;
using SocialMedia.Core.Enumerations;
using SocialMedia.Core.Exceptions;

namespace SocialMedia.Application.Services;

public class PostService : IPostService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IFileUploader _fileUploader;
    private readonly IUserService _userService;
    private readonly ICommentService _commentService;
    private readonly ILogger<PostService> _logger;

    public PostService(IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor,
        IFileUploader fileUploader, IUserService userService, ICommentService commentService, ILogger<PostService> logger)
    {
        _unitOfWork = unitOfWork;
        _httpContextAccessor = httpContextAccessor;
        _fileUploader = fileUploader;
        _userService = userService;
        _commentService = commentService;
        _logger=logger;
    }
    public async Task<PostDto> CreateAsync(CreatePostDto createPostDto)
    {
        var user = _userService.GetAuthenticatedUser();
        if (user == null)
        {
            throw new UnAuthenticatedException("User is not authenticated.");
            _logger.LogInformation("Unauthenticated user tried to create a post.");
        }
        var post = new Post
        {
            Content = createPostDto.Content,
            UserId = user.Id,
            Attachments = new List<PostAttachment>()
        };
        _logger.LogInformation($"Creating a new post for user{ user.Id}");
        foreach (var attachment in createPostDto.Attachments)
        {
            (StorageProvider storageType, AttachmentType attachmentType, string url) = await _fileUploader.UploadAsync(attachment, "posts-attachments");
            post.Attachments.Add(new PostAttachment
            {

                AttachmentType = attachmentType,
                Url = url,
                StorageProvider = storageType
            });
        }
        _unitOfWork.Posts.Add(post);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Post created successfully with ID {PostId}", post.Id);
        return new PostDto
        {
            Id = post.Id,
            Content = post.Content,
            Attachments = post.Attachments.Select(a => new AttachmentDto()
            {
                Id = a.Id,
                Url = a.Url
            }).ToList(),
            CreatedBy = new UserDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                AvatarUrl = user.AvatarUrl
            },
            ReactsCount = 0,
            CommentsCount = 0,
            Comments = null,
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt
        };
        _logger!.LogInformation("Returning PostDto for post ID {PostId}", post.Id);
    }

    public async Task<PostDto> UpdateAsync(UpdatePostDto updatePostDto)
    {
        // check if the logged in user is the owner of the post
        var user = _userService.GetAuthenticatedUser();
        if (user == null)
        {
            throw new UnAuthenticatedException("User is not authenticated.");
        }
        var post = await _unitOfWork.Posts.GetAsync(p => p.Id == updatePostDto.PostId, ["Attachments"]);
        if (post == null)
        {
            throw new BadRequestException("Post not found.");
        }
        if (user.Id != post.UserId)
        {
            throw new UnAuthorizedException("User not authorized to update this post.");
        }
        // update the content of the post then delete all deleted attachments ids and insert any new attachments 
        if (updatePostDto.Content is not null) post.Content = updatePostDto.Content;
        post.UpdatedAt = DateTime.Now;

        if (updatePostDto.AddedAttachments != null)
        {
            foreach (var attachment in updatePostDto.AddedAttachments)
            {
                (StorageProvider storageType, AttachmentType attachmentType, string url) = await _fileUploader.UploadAsync(attachment, "posts-attachments");
                post.Attachments?.Add(new PostAttachment
                {
                    AttachmentType = attachmentType,
                    Url = url,
                    StorageProvider = storageType
                });
            }
        }
        await _unitOfWork.SaveChangesAsync();
        if (updatePostDto.DeletedAttachmentIds != null)
        {
            foreach (var attachmentId in updatePostDto.DeletedAttachmentIds)
            {
                var attachment = post.Attachments?.FirstOrDefault(a => a.Id == attachmentId);
                if (attachment != null)
                {
                    post.Attachments?.Remove(attachment);
                    await _fileUploader.DeleteAsync(attachment.Url);
                }
            }
        }
        return new PostDto
        {
            Id = post.Id,
            Content = post.Content,
            Attachments = post.Attachments.Select(a => new AttachmentDto()
            {
                Id = a.Id,
                Url = a.Url
            }).ToList(),
            CreatedBy = new UserDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                AvatarUrl = user.AvatarUrl
            },
            ReactsCount = post.ReactionsCount,
            CommentsCount = post.CommentsCount,
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt
        };
    }
    public async Task<PagedList<UserPostsDto>> GetPagedPostsAsync(int userId, int page, int pageSize)
    {
        var user = await _unitOfWork.Users.GetAsync(u => u.Id == userId);
        if (user is null)
        {
            throw new BadRequestException("User not found.");
        }
        var posts = await _unitOfWork.Posts.GetAllAsync(page, pageSize, p => p.UserId == userId, p => p.CreatedAt, "desc", ["Attachments"]);
        var postsCount = await _unitOfWork.Posts.CountAsync(p => p.UserId == userId);
        return new(postsCount, pageSize, page, posts.Select(p => new UserPostsDto()
        {
            Id = p.Id,
            Content = p.Content,
            Attachments = p.Attachments?.Select(a => new AttachmentDto
            {
                Id = a.Id,
                Url = a.Url
            }).ToList() ?? new List<AttachmentDto>(),
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt,
            ReactsCount = p.ReactionsCount,
            CommentsCount = p.CommentsCount
        }).ToList());
    }

    public async Task<PostDto> GetPostAsync(int postId, int commentPageSize, int commentRepliesSize)
    {
        var post = await _unitOfWork.Posts.GetAsync(p => p.Id == postId, ["Attachments", "User.Avatar"]);
        if (post is null)
        {
            throw new BadRequestException("Post not found.");
        }
        var postComments = await _unitOfWork.Comments.GetAllAsync(1, commentPageSize, commentRepliesSize, postId);
        return new()
        {
            Id = post.Id,
            Content = post.Content,
            Attachments = post.Attachments?.Select(a => new AttachmentDto
            {
                Id = a.Id,
                Url = a.Url
            }).ToList() ?? new List<AttachmentDto>(),
            CreatedBy = new UserDto
            {
                Id = post.User.Id,
                Name = post.User.FirstName + " " + post.User.LastName,
                Email = post.User.Email,
                AvatarUrl = post.User.Avatar?.Url ?? ""
            },
            ReactsCount = post.ReactionsCount,
            CommentsCount = post.CommentsCount,
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt,
            Comments = await _commentService.GetPagedCommentsAsync(postId, 1, commentPageSize, commentRepliesSize)
        };
    }

    public async Task DeleteAsync(int postId)
    {
        var tokenUser = _userService.GetAuthenticatedUser();
        if (tokenUser is null) throw new UnAuthenticatedException("User not authenticated.");
        var post = await _unitOfWork.Posts.GetAsync(p => p.Id == postId);
        if (post is null) throw new BadRequestException("Post not found.");
        if (post.UserId != tokenUser.Id) throw new UnAuthorizedException("User not authorized to delete this post.");
        post.IsDeleted = true;
        post.DeletedAt = DateTime.Now;
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<PagedList<UserPostsDto>> GetPagedDeletedPostsAsync(int page, int pageSize)
    {
        var userToken = _userService.GetAuthenticatedUser();
        if (userToken is null) throw new UnAuthenticatedException("User not authenticated.");
        var user = await _unitOfWork.Users.GetAsync(u => u.Id == userToken.Id);
        if (user is null)
        {
            throw new BadRequestException("User not found.");
        }
        var posts = await _unitOfWork.Posts.GetAllDeletedPostsAsync(userToken.Id, page, pageSize);
        var postsCount = await _unitOfWork.Posts.CountAsync(p => p.UserId == userToken.Id);
        return new(postsCount, pageSize, page, posts.Select(p => new UserPostsDto()
        {
            Id = p.Id,
            Content = p.Content,
            Attachments = p.Attachments?.Select(a => new AttachmentDto
            {
                Id = a.Id,
                Url = a.Url
            }).ToList() ?? new List<AttachmentDto>(),
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt,
            DeletedAt = p.DeletedAt,
            ReactsCount = p.ReactionsCount,
            CommentsCount = p.CommentsCount
        }).ToList());
    }

    public async Task<UserPostsDto> RestoreDeletedPostAsync(int postId)
    {
        var userToken = _userService.GetAuthenticatedUser();
        if (userToken is null) throw new UnAuthenticatedException("User is not authenticated.");
        var post = await _unitOfWork.Posts.GetDeletedPostAsync(postId);
        if (post is null) throw new BadRequestException("Post not found.");
        if (post.UserId != userToken.Id) throw new UnAuthorizedException("User is not authorized to restore this post.");
        post.IsDeleted = false;
        post.DeletedAt = null;
        await _unitOfWork.SaveChangesAsync();
        return new UserPostsDto()
        {
            Id = post.Id,
            Content = post.Content,
            Attachments = post.Attachments?.Select(a => new AttachmentDto
            {
                Id = a.Id,
                Url = a.Url
            }).ToList() ?? new List<AttachmentDto>(),
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt,
            DeletedAt = post.DeletedAt,
            ReactsCount = post.ReactionsCount,
            CommentsCount = post.CommentsCount
        };
    }

    public async Task PermanentDeleteAsync(int postId)
    {
        var userToken = _userService.GetAuthenticatedUser();
        if (userToken is null) throw new UnAuthenticatedException("User is not authenticated.");
        var post = await _unitOfWork.Posts.GetAsync(postId);
        if (post is null) throw new BadRequestException("Post not found.");
        if (post.UserId != userToken.Id) throw new UnAuthorizedException("User not authorized to permanently delete this post.");
        var success = await _unitOfWork.Posts.PermanentDeleteAsync(postId);
        if (!success) throw new BadRequestException("Error happened while deleting the post try again later.");
    }
}
