using System.Runtime.InteropServices;
namespace Borealis.Vulkan.Bindings;

// Core Vulkan 1.0 render-pass ABI. Alpha 4 uses one inline graphics subpass.
[StructLayout(LayoutKind.Sequential)]
internal struct VkLegacyAttachment
{
    public uint flags;
    public VkFormat format;
    public uint samples;
    public int loadOp, storeOp, stencilLoadOp, stencilStoreOp;
    public VkImageLayout initialLayout, finalLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkLegacyAttachmentRef
{
    public uint attachment;
    public VkImageLayout layout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkLegacySubpass
{
    public uint flags;
    public int pipelineBindPoint;
    public uint inputAttachmentCount;
    public VkLegacyAttachmentRef* pInputAttachments;
    public uint colorAttachmentCount;
    public VkLegacyAttachmentRef* pColorAttachments;
    public VkLegacyAttachmentRef* pResolveAttachments;
    public VkLegacyAttachmentRef* pDepthStencilAttachment;
    public uint preserveAttachmentCount;
    public uint* pPreserveAttachments;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkLegacyRenderPassCreateInfo
{
    public VkStructureType sType;
    public void* pNext;
    public uint flags, attachmentCount;
    public VkLegacyAttachment* pAttachments;
    public uint subpassCount;
    public VkLegacySubpass* pSubpasses;
    public uint dependencyCount;
    public void* pDependencies;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkLegacyFramebufferCreateInfo
{
    public VkStructureType sType;
    public void* pNext;
    public uint flags;
    public ulong renderPass;
    public uint attachmentCount;
    public ulong* pAttachments;
    public uint width, height, layers;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkLegacyRenderPassBeginInfo
{
    public VkStructureType sType;
    public void* pNext;
    public ulong renderPass, framebuffer;
    public VkRect2D renderArea;
    public uint clearValueCount;
    public VkClearValue* pClearValues;
}
